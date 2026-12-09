using System;
using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.Linq;
using System.Text.RegularExpressions;
using System.Data.SqlClient;
using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Exiled.API.Features;

namespace CSARCHsPlugins.API.Progression
{
    internal sealed class SqlPlayerProgress
    {
        private const int UserIdLength = 128;
        private static readonly Regex OdbcParameter = new Regex(
            @"(?<!@)@(userId|steam64|points|name|id)\b", RegexOptions.CultureInvariant);
        private readonly bool useOdbc;
        private readonly string connectionString;
        private readonly string outbox;
        private readonly CancellationTokenSource shutdown = new CancellationTokenSource();
        private readonly ConcurrentDictionary<string, string> requested = new ConcurrentDictionary<string, string>();
        private readonly ConcurrentDictionary<string, Snapshot> totals = new ConcurrentDictionary<string, Snapshot>();
        private bool schemaReady;

        public SqlPlayerProgress(PlayerProgressionConfig config, string outbox)
        {
            string variable = config.ConnectionStringEnvironmentVariable;
            string fromEnvironment = string.IsNullOrWhiteSpace(variable)
                ? null : Environment.GetEnvironmentVariable(variable);
            connectionString = string.IsNullOrWhiteSpace(fromEnvironment) ? config.ConnectionString : fromEnvironment;
            useOdbc = Regex.IsMatch(connectionString ?? string.Empty, @"^\s*(Driver|DSN|FILEDSN)\s*=",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            this.outbox = outbox;
        }

        private bool IsConfigured => !string.IsNullOrWhiteSpace(connectionString);

        public void Start()
        {
            if (!IsConfigured)
            {
                Log.Warn("[PlayerProgression] SQL Server connection string is missing. Levels are unavailable.");
                return;
            }

            CancellationToken token = shutdown.Token;
            _ = Task.Run(() => RunAsync(token));
        }

        public void Stop() => shutdown.Cancel();

        public void Track(string userId, string nickname = null)
        {
            if (!IsConfigured || !IsValidUserId(userId))
                return;

            if (string.IsNullOrEmpty(nickname))
                requested.TryAdd(userId, string.Empty);
            else
                requested[userId] = nickname.Length <= 128 ? nickname : nickname.Substring(0, 128);
        }

        public string GetLevel(string userId)
        {
            if (!IsConfigured || !IsValidUserId(userId))
                return "？";

            if (!totals.TryGetValue(userId, out Snapshot snapshot))
            {
                Track(userId);
                return "？";
            }

            return snapshot.Level.ToString(CultureInfo.InvariantCulture);
        }

        public Snapshot GetFreshProfile(string userId)
        {
            return IsValidUserId(userId) && totals.TryGetValue(userId, out Snapshot profile) &&
                Stopwatch.GetTimestamp() - profile.ReadAt < Stopwatch.Frequency * 30L ? profile : null;
        }

        public void Award(string userId, int points)
        {
            if (!IsConfigured || !IsValidUserId(userId))
                return;

            try
            {
                Directory.CreateDirectory(outbox);
                string path = Path.Combine(outbox, Guid.NewGuid().ToString("N"));
                using (var stream = new FileStream(path + ".tmp", FileMode.CreateNew, FileAccess.Write))
                using (var writer = new StreamWriter(stream))
                {
                    writer.WriteLine(userId);
                    writer.WriteLine(points.ToString(CultureInfo.InvariantCulture));
                    writer.Flush();
                    stream.Flush(true);
                }

                File.Move(path + ".tmp", path + ".award");
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Log.Error($"[PlayerProgression] Could not journal a {points}-point award ({exception.GetType().Name}).");
            }
        }

        private async Task RunAsync(CancellationToken token)
        {
            bool errorLogged = false;
            while (!token.IsCancellationRequested)
            {
                int delay = 1000;
                string phase = "outbox";
                try
                {
                    Directory.CreateDirectory(outbox);
                    string[] files = Directory.GetFiles(outbox, "*.award");
                    if (!schemaReady || files.Length > 0 || !requested.IsEmpty)
                    {
                        phase = "open";
                        using (DbConnection connection = useOdbc
                            ? (DbConnection)new OdbcConnection(connectionString)
                            : new SqlConnection(connectionString))
                        {
                            await connection.OpenAsync(token).ConfigureAwait(false);
                            if (!schemaReady)
                            {
                                phase = "schema";
                                await EnsureSchemaAsync(connection, token).ConfigureAwait(false);
                                schemaReady = true;
                                Log.Info($"[PlayerProgression] SQL Server connected via {(useOdbc ? "ODBC" : "SqlClient")}.");
                            }

                            phase = "awards";
                            foreach (string file in files)
                            {
                                token.ThrowIfCancellationRequested();
                                await ReplayAsync(connection, file, token).ConfigureAwait(false);
                            }

                            phase = "profiles";
                            foreach (string userId in requested.Keys)
                            {
                                if (requested.TryRemove(userId, out string nickname))
                                {
                                    try
                                    {
                                        await RefreshAsync(connection, userId, nickname, token).ConfigureAwait(false);
                                    }
                                    catch
                                    {
                                        requested.TryAdd(userId, nickname);
                                        throw;
                                    }
                                }
                            }
                        }
                    }

                    if (errorLogged)
                        Log.Info("[PlayerProgression] SQL Server synchronization resumed.");
                    errorLogged = false;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    if (!errorLogged)
                    {
                        Log.Error($"[PlayerProgression] SQL Server synchronization paused during {phase} " +
                            $"({DescribeError(exception)}). Pending awards will retry.");
                    }

                    errorLogged = true;
                    schemaReady = false;
                    delay = 5000;
                }

                try
                {
                    await Task.Delay(delay, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        private static async Task EnsureSchemaAsync(DbConnection connection, CancellationToken token)
        {
            const string sql = @"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @lockResult int;
EXEC @lockResult = sys.sp_getapplock
    @Resource = N'CSARCH.PlayerPointAwards.Schema', @LockMode = N'Exclusive', @LockTimeout = 10000;
IF @lockResult < 0
    THROW 50001, 'Could not lock player progression schema.', 1;
IF OBJECT_ID(N'dbo.CSARCH_PlayerPointAwards', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CSARCH_PlayerPointAwards (
        AwardId uniqueidentifier NOT NULL PRIMARY KEY,
        UserId nvarchar(128) COLLATE Latin1_General_100_BIN2 NOT NULL,
        Points int NOT NULL CHECK (Points > 0)
    );
    CREATE INDEX IX_CSARCH_PlayerPointAwards_UserId
        ON dbo.CSARCH_PlayerPointAwards(UserId) INCLUDE (Points);
END;
IF OBJECT_ID(N'dbo.CSARCH_PlayerProfiles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CSARCH_PlayerProfiles (
        UserId nvarchar(128) COLLATE Latin1_General_100_BIN2 NOT NULL PRIMARY KEY,
        Steam64Id bigint NULL,
        PlayerName nvarchar(128) NULL,
        Points bigint NOT NULL DEFAULT (0) CHECK (Points >= 0),
        Level AS (
            CASE WHEN Points < 1000 THEN Points / 50
                 WHEN Points < 3250 THEN 20 + (Points - 1000) / 75
                 WHEN Points < 8000 THEN 50 + (Points - 3250) / 95
                 ELSE 100 + (Points - 8000) / 120 END
        ) PERSISTED,
        LastSeenUtc datetime2(0) NULL
    );
    CREATE INDEX IX_CSARCH_PlayerProfiles_Steam64Id ON dbo.CSARCH_PlayerProfiles(Steam64Id);
    INSERT INTO dbo.CSARCH_PlayerProfiles (UserId, Steam64Id, Points)
    SELECT UserId,
        CASE WHEN LEN(UserId) = 23 AND RIGHT(UserId, 6) = N'@steam'
             AND LEFT(UserId, 17) NOT LIKE N'%[^0-9]%'
             THEN TRY_CONVERT(bigint, LEFT(UserId, 17)) END,
        SUM(CONVERT(bigint, Points))
    FROM dbo.CSARCH_PlayerPointAwards GROUP BY UserId;
END;
IF OBJECT_ID(N'dbo.CSARCH_PlayerAssignments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CSARCH_PlayerAssignments (
        Steam64Id bigint NOT NULL PRIMARY KEY,
        BadgeText nvarchar(64) NULL,
        BadgeColor nvarchar(32) NULL,
        RemoteAdminGroup nvarchar(64) NULL
    );
END;
COMMIT TRANSACTION;";
            using (var command = CreateCommand(connection, sql))
                await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
        }

        private async Task ReplayAsync(DbConnection connection, string file, CancellationToken token)
        {
            string[] data;
            try
            {
                data = File.ReadAllLines(file);
            }
            catch (FileNotFoundException)
            {
                return;
            }

            if (data.Length != 2 || !IsValidUserId(data[0]) ||
                !Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out Guid awardId) ||
                !int.TryParse(data[1], NumberStyles.None, CultureInfo.InvariantCulture, out int points) || points <= 0)
            {
                Log.Error("[PlayerProgression] Invalid award journal entry. Renaming it for inspection.");
                File.Move(file, file + ".invalid");
                return;
            }

            const string sql = @"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
INSERT INTO dbo.CSARCH_PlayerPointAwards (AwardId, UserId, Points)
SELECT @id, @userId, @points
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.CSARCH_PlayerPointAwards WITH (UPDLOCK, HOLDLOCK) WHERE AwardId = @id
);
IF @@ROWCOUNT = 1
BEGIN
    UPDATE dbo.CSARCH_PlayerProfiles WITH (UPDLOCK, HOLDLOCK)
        SET Points = Points + @points WHERE UserId = @userId;
    IF @@ROWCOUNT = 0
        INSERT INTO dbo.CSARCH_PlayerProfiles(UserId, Steam64Id, Points) VALUES (@userId, @steam64, @points);
END;
COMMIT TRANSACTION;";
            using (DbCommand command = CreateCommand(connection, sql,
                ("id", DbType.Guid, 0, (object)awardId),
                ("userId", DbType.String, UserIdLength, data[0]),
                ("points", DbType.Int32, 0, points),
                ("steam64", DbType.Int64, 0, GetSteamParameter(data[0]))))
            {
                await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
            }

            Track(data[0]);
            File.Delete(file);
        }

        private async Task RefreshAsync(DbConnection connection, string userId, string nickname, CancellationToken token)
        {
            const string sql = @"
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;
UPDATE dbo.CSARCH_PlayerProfiles WITH (UPDLOCK, HOLDLOCK)
    SET PlayerName = COALESCE(@name, PlayerName),
        LastSeenUtc = CASE WHEN @name IS NOT NULL AND
            (LastSeenUtc IS NULL OR LastSeenUtc < DATEADD(minute, -1, SYSUTCDATETIME()))
            THEN SYSUTCDATETIME() ELSE LastSeenUtc END
    WHERE UserId = @userId;
IF @@ROWCOUNT = 0
    INSERT INTO dbo.CSARCH_PlayerProfiles (UserId, Steam64Id, PlayerName, LastSeenUtc)
    VALUES (@userId, @steam64, @name, CASE WHEN @name IS NOT NULL THEN SYSUTCDATETIME() END);
COMMIT TRANSACTION;
SELECT p.Level, a.BadgeText, a.BadgeColor, a.RemoteAdminGroup
FROM dbo.CSARCH_PlayerProfiles AS p
LEFT JOIN dbo.CSARCH_PlayerAssignments AS a ON a.Steam64Id = @steam64
WHERE p.UserId = @userId;";
            using (DbCommand command = CreateCommand(connection, sql,
                ("userId", DbType.String, UserIdLength, userId),
                ("name", DbType.String, 128, string.IsNullOrEmpty(nickname) ? (object)DBNull.Value : nickname),
                ("steam64", DbType.Int64, 0, GetSteamParameter(userId))))
            {
                using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
                {
                    if (await reader.ReadAsync(token).ConfigureAwait(false))
                        totals[userId] = new Snapshot(reader.GetInt64(0), ReadString(reader, 1),
                            ReadString(reader, 2), ReadString(reader, 3));
                }
            }
        }

        private static string ReadString(DbDataReader reader, int index) =>
            reader.IsDBNull(index) ? null : reader.GetString(index);

        private static DbCommand CreateCommand(DbConnection connection, string sql,
            params (string Name, DbType Type, int Size, object Value)[] parameters)
        {
            DbCommand command = connection.CreateCommand();
            if (connection is OdbcConnection)
            {
                // ODBC binds every marker in SQL order, including repeated parameters.
                command.CommandText = OdbcParameter.Replace(sql, match =>
                {
                    AddParameter(command, parameters.First(parameter => parameter.Name == match.Groups[1].Value));
                    return "?";
                });
            }
            else
            {
                command.CommandText = sql;
                foreach (var parameter in parameters)
                    AddParameter(command, parameter);
            }

            return command;
        }

        private static void AddParameter(DbCommand command, (string Name, DbType Type, int Size, object Value) value)
        {
            DbParameter parameter = command.CreateParameter();
            parameter.ParameterName = "@" + value.Name;
            parameter.DbType = value.Type;
            if (value.Size > 0)
                parameter.Size = value.Size;
            parameter.Value = value.Value;
            command.Parameters.Add(parameter);
        }

        private static object GetSteamParameter(string userId) =>
            TryGetSteam64(userId, out long steam64) ? (object)steam64 : DBNull.Value;

        private static string DescribeError(Exception exception)
        {
            if (exception is AggregateException aggregate)
                return string.Join("; ", aggregate.Flatten().InnerExceptions.Select(DescribeError));

            string description = exception.GetType().Name;
            if (exception is SqlException sql)
                description += $" #{sql.Number}";
            if (exception is OdbcException odbc)
                description += " " + string.Join(", ", odbc.Errors.Cast<OdbcError>()
                    .Select(error => $"{error.SQLState}/{error.NativeError}").Distinct());
            if (exception is NotSupportedException &&
                exception.Message.IndexOf("TLS", StringComparison.OrdinalIgnoreCase) >= 0)
                description += ": TLS unavailable";

            return exception.InnerException == null
                ? description : description + " -> " + DescribeError(exception.InnerException);
        }

        public static bool TryGetSteam64(string userId, out long steam64)
        {
            steam64 = 0;
            return userId?.Length == 23 && userId.EndsWith("@steam", StringComparison.Ordinal) &&
                long.TryParse(userId.Substring(0, 17), NumberStyles.None, CultureInfo.InvariantCulture, out steam64) &&
                steam64 >= 10000000000000000L;
        }

        private static bool IsValidUserId(string userId) => !string.IsNullOrWhiteSpace(userId) &&
            userId.Length <= UserIdLength && userId.IndexOfAny(new[] { '\r', '\n' }) < 0;

        internal sealed class Snapshot
        {
            public Snapshot(long level, string badgeText, string badgeColor, string remoteAdminGroup)
            {
                Level = level;
                BadgeText = badgeText;
                BadgeColor = badgeColor;
                RemoteAdminGroup = remoteAdminGroup;
            }

            public long Level { get; }
            public string BadgeText { get; }
            public string BadgeColor { get; }
            public string RemoteAdminGroup { get; }
            public long ReadAt { get; } = Stopwatch.GetTimestamp();
        }
    }
}
