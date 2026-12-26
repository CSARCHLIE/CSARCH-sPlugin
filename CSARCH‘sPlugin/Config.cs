using InventorySystem.Items;
using CSARCHsPlugins.API.Enums;
using Exiled.API.Enums;
using Exiled.API.Interfaces;
using System.ComponentModel;
using System.Collections.Generic;
namespace CSARCHsPlugins
{
    public class Config : IConfig
    {
        [Description("是否启用插件；格式：true/false")]
        public bool IsEnabled { get; set; } = true;
        [Description("是否启用调试模式；格式：true/false")]
        public bool Debug { get; set; } = false;
        [Description("D级人员发卡系统配置；格式：YAML 配置区块，字段说明见下方")]
        public GiveKeyCardConfig GiveKeyCard { get; set; } = new GiveKeyCardConfig();
        [Description("无限子弹系统配置；格式：YAML 配置区块，字段说明见下方")]
        public InfiniteAmmoConfig InfiniteAmmo { get; set; } = new InfiniteAmmoConfig();
        [Description("清洁工系统配置；格式：YAML 配置区块，字段说明见下方")]
        public CleanerConfig Cleaner { get; set; } = new CleanerConfig();
        [Description("感应卡系统配置；格式：YAML 配置区块，字段说明见下方")]
        public KeycardSystemConfig KeycardSystem { get; set; } = new KeycardSystemConfig();
        [Description("SCP-207 不掉血配置；格式：YAML 配置区块，字段说明见下方")]
        public Scp207Config SCP207 { get; set; } = new Scp207Config();

        [Description("MTF 列兵钥匙卡修正配置；格式：YAML 配置区块，字段说明见下方")]
        public MTFKeycardConfig MTFKeycard { get; set; } = new MTFKeycardConfig();

        [Description("SCP-3114 替换配置；格式：YAML 配置区块，字段说明见下方")]
        public SCP3114Config SCP3114 { get; set; } = new SCP3114Config();

        [Description("SCP 脱战静止回血配置；格式：YAML 配置区块，字段说明见下方")]
        public SCPHealthPlusConfig SCPHealthPlus { get; set; } = new SCPHealthPlusConfig();

        [Description("玩家积分 SQL Server 配置")]
        public PlayerProgressionConfig PlayerProgression { get; set; } = new PlayerProgressionConfig();

        [Description("玩家名称和队伍状态 UI 配置")]
        public PlayerNameDisplayConfig PlayerNameDisplay { get; set; } = new PlayerNameDisplayConfig();

        [Description("轻收容区守护系统配置；格式：YAML 配置区块，字段说明见下方")]
        public LightContainmentGuardConfig LightContainmentGuard { get; set; } = new LightContainmentGuardConfig();

        [Description("武器数值自定义配置；格式：YAML 配置区块，字段说明见下方")]
        public WeaponStatsConfig WeaponStats { get; set; } = new WeaponStatsConfig();

        [Description("回合开始前自定义候场界面配置；格式：YAML 配置区块，字段说明见下方")]
        public PreRoundLobbyConfig PreRoundLobby { get; set; } = new PreRoundLobbyConfig();

        [Description("轻收容区真实时间净化配置；格式：YAML 配置区块，字段说明见下方")]
        public Lcz15minConfig Lcz15min { get; set; } = new Lcz15minConfig();

        [Description("控制台聊天提示配置；格式：YAML 配置区块，字段说明见下方")]
        public ConsoleChatConfig ConsoleChat { get; set; } = new ConsoleChatConfig();
    }

    public class Lcz15minConfig
    {
        [Description("是否启用轻收容区真实时间净化；格式：true/false")]
        public bool IsEnabled { get; set; } = true;

        [Description("回合开始后首次净化广播的延迟；格式：非负秒数")]
        public float InitialDelay { get; set; } = 42f;

        [Description("正式净化倒计时时长；格式：正数秒；原版广播文字按15分钟设置")]
        public float Duration { get; set; } = 900f;

        [Description("是否启用净化计时调试日志；格式：true/false")]
        public bool Debug { get; set; } = false;
    }

    public class ConsoleChatConfig
    {
        [Description("是否启用控制台聊天提示；格式：true/false")]
        public bool Enabled { get; set; } = true;

        [Description("聊天提示最多显示的消息条数；格式：正整数")]
        public int MaxMessages { get; set; } = 6;

        [Description("消息在提示中保留的时间；格式：正数秒")]
        public float MessageLifetime { get; set; } = 6f;

        [Description("聊天提示刷新间隔；格式：正数秒")]
        public float UpdateInterval { get; set; } = 0.2f;

        [Description("聊天提示水平坐标；格式：数字")]
        public float HintX { get; set; } = 0f;

        [Description("聊天提示垂直坐标；格式：数字")]
        public float HintY { get; set; } = 250f;
    }

    public class PreRoundLobbyConfig
    {
        [Description("是否启用自定义候场界面；格式：true/false")]
        public bool Enabled { get; set; } = false;

        [Description("仅在候场使用的 RoleTypeId。正式回合由游戏分配角色。")]
        public PlayerRoles.RoleTypeId Role { get; set; } = PlayerRoles.RoleTypeId.ClassD;

        [Description("倒计时剩余多少秒时临时切换玩家为观察者；格式：非负整数，0 表示不切换")]
        public int SpectatorCountdownThreshold { get; set; } = 3;

        [Description("是否尝试隐藏服务器场景中的 StartRound 对象；客户端倒计时是否隐藏取决于游戏版本。")]
        public bool HideNativeCountdown { get; set; } = true;

        [Description("候场状态同步和原生倒计时隐藏的刷新间隔；格式：正数秒")]
        public float UpdateInterval { get; set; } = 0.2f;

        [Description("角色切换后的状态刷新延迟；格式：非负秒数")]
        public float RoleRefreshDelay { get; set; } = 0.2f;

        [Description("等待期间玩家复活坐标 X；格式：数字（Unity 世界坐标）")]
        public float XPosition { get; set; } = 0f;

        [Description("等待期间玩家复活坐标 Y；格式：数字（Unity 世界坐标）")]
        public float YPosition { get; set; } = 1000f;

        [Description("等待期间玩家复活坐标 Z；格式：数字（Unity 世界坐标）")]
        public float ZPosition { get; set; } = 0f;

        [Description("RueI 倒计时文本；格式：富文本字符串，可用 {time} 表示剩余秒数")]
        public string CountdownText { get; set; } = "<color=white>回合开始倒计时：{time} 秒</color>";

        [Description("倒计时提示 X 坐标；格式：整数")]
        public int HintXPosition { get; set; } = 0;

        [Description("倒计时提示 Y 坐标；格式：整数")]
        public int HintYPosition { get; set; } = 900;
    }
    public class WeaponStatsConfig
    {
        [Description("是否启用武器数值自定义总开关；格式：true/false")]
        public bool Enabled { get; set; } = true;

        [Description("每种枪械的独立属性配置，键为 FirearmType 枚举；每把枪均可单独开关，false 表示不修改该枪。可用键：Com15, Com18, E11SR, Crossvec, FSP9, Logicer, Revolver, AK, Shotgun, Com45, ParticleDisruptor, FRMG0, A7, Scp127")]
        public Dictionary<FirearmType, WeaponStatsOverride> Weapons { get; set; } = new Dictionary<FirearmType, WeaponStatsOverride>
        {
            { FirearmType.Com15, new WeaponStatsOverride() },
            { FirearmType.Com18, new WeaponStatsOverride() },
            { FirearmType.E11SR, new WeaponStatsOverride() },
            { FirearmType.Crossvec, new WeaponStatsOverride() },
            { FirearmType.FSP9, new WeaponStatsOverride() },
            { FirearmType.Logicer, new WeaponStatsOverride() },
            { FirearmType.Revolver, new WeaponStatsOverride() },
            { FirearmType.AK, new WeaponStatsOverride() },
            { FirearmType.Shotgun, new WeaponStatsOverride() },
            { FirearmType.Com45, new WeaponStatsOverride() },
            { FirearmType.ParticleDisruptor, new WeaponStatsOverride() },
            { FirearmType.FRMG0, new WeaponStatsOverride() },
            { FirearmType.A7, new WeaponStatsOverride() },
            { FirearmType.Scp127, new WeaponStatsOverride() },
        };
    }

    public class WeaponStatsOverride
    {
        [Description("是否修改此枪械；格式：true/false。false 时忽略此枪械下的所有属性")]
        public bool Enabled { get; set; } = false;

        [Description("单发基础伤害；格式：非负数字，null 表示不覆盖")]
        public float? Damage { get; set; } = null;

        [Description("服务端允许的最短射击间隔；格式：大于 0 的秒/发数字。可降低有效射速；客户端原生射速限制无法由服务端插件加快。null 表示不限制")]
        public float? FireRate { get; set; } = null;

        [Description("武器散布/精度参数；格式：非负数字，null 表示不覆盖")]
        public float? Inaccuracy { get; set; } = null;

        [Description("基础穿透力；格式：0 到 1 之间的小数，null 表示不覆盖")]
        public float? Penetration { get; set; } = null;

        [Description("伤害衰减距离；格式：非负数字，null 表示不覆盖")]
        public float? DamageFalloffDistance { get; set; } = null;

        [Description("服务端后坐力模块的动画时间；客户端画面由本地模块控制，纯服务端插件无法改变。null 表示不覆盖")]
        public float? RecoilAnimationTime { get; set; } = null;

        [Description("后坐力 Z 轴；格式：数字，null 表示不覆盖")]
        public float? RecoilZAxis { get; set; } = null;

        [Description("后坐力视野变化；格式：数字，null 表示不覆盖")]
        public float? RecoilFovKick { get; set; } = null;

        [Description("垂直后坐力；格式：数字，null 表示不覆盖")]
        public float? RecoilUpKick { get; set; } = null;

        [Description("水平后坐力；格式：数字，null 表示不覆盖")]
        public float? RecoilSideKick { get; set; } = null;
    }

    public class Scp207Config
    {
        [Description("是否启用 SCP-207 无扣血；格式：true/false")]
        public bool Enabled { get; set; } = true;
    }
    public class MTFKeycardConfig
    {
        [Description("是否启用 MTF 列兵钥匙卡修正（将 KeycardMTFOperative 替换为 KeycardMTFPrivate）；格式：true/false")]
        public bool Enabled { get; set; } = true;
    }
    public class GiveKeyCardConfig
    {
        [Description("是否给予 D 级人员钥匙卡；格式：true/false")]
        public bool GiveKeycard { get; set; } = true;
        [Description("广播持续时间；格式：非负整数秒，0 表示不显示")]
        public ushort BroadcastDuration { get; set; } = 10;
        [Description("广播消息内容；格式：支持游戏富文本的字符串")]
        public string BroadcastMessage { get; set; } = "<color=orange>你已被发放D级人员卡，请注意保管好您的钥匙卡。</color>";
        [Description("给予 D 级人员的卡片类型；请填写 ItemType 钥匙卡枚举：KeycardJanitor, KeycardScientist, KeycardResearchCoordinator, KeycardZoneManager, KeycardGuard, KeycardMTFPrivate, KeycardContainmentEngineer, KeycardMTFOperative, KeycardMTFCaptain, KeycardFacilityManager, KeycardChaosInsurgency, KeycardO5, KeycardCustomTaskForce, KeycardCustomSite02, KeycardCustomManagement, KeycardCustomMetalCase")]
        public ItemType KeycardType { get; set; } = ItemType.KeycardJanitor;
        [Description("是否清空 D 级人员的物品栏；格式：true/false")]
        public bool ClearInventory { get; set; } = true;
        [Description("是否在发卡时广播；格式：true/false")]
        public bool BroadcastEnabled { get; set; } = true;
        [Description("广播前缀；格式：支持游戏富文本的字符串")]
        public string BroadcastPrefix { get; set; } = "<color=orange>[发卡]</color> ";
        [Description("发卡广播模板；格式：支持富文本的字符串，可用 {prefix} 和 {player} 占位")]
        public string BroadcastMessageTemplate { get; set; } = "{prefix}你已被发放D级人员卡，请注意保管好您的钥匙卡。";
    }
    public class InfiniteAmmoConfig
    {
        [Description("是否启用无限子弹；格式：true/false")]
        public bool Enabled { get; set; } = true;
        [Description("排除无限子弹的枪械；格式：ItemType 枚举列表，空列表表示不排除。可填写：GunCOM15, GunCOM18, GunE11SR, GunCrossvec, GunFSP9, GunLogicer, GunRevolver, GunAK, GunShotgun, GunCom45, ParticleDisruptor, GunFRMG0, GunA7, GunSCP127。示例：\n- GunAK\n- GunShotgun")]
        public List<ItemType> ExcludedWeapons { get; set; } = new List<ItemType>();
    }
    public class CleanerConfig
    {
        [Description("是否启用清洁工；格式：true/false")]
        public bool Enabled { get; set; } = true;
        [Description("清洁间隔；格式：正数秒")]
        public float Interval { get; set; } = 180f;
        [Description("是否清理尸体；格式：true/false")]
        public bool CleanRagdolls { get; set; } = true;
        [Description("是否清理弹药；格式：true/false")]
        public bool CleanAmmo { get; set; } = true;
        [Description("广播持续时间；格式：非负整数秒")]
        public ushort BroadcastDuration { get; set; } = 8;
        [Description("清理广播模板；格式：支持富文本的字符串，可用 {rag} 和 {ammo} 显示清理数量")]
        public string BroadcastMessage { get; set; } = "<color=yellow>清理完成 | 尸体:{rag} 弹药:{ammo}</color>";
        [Description("是否在清理完成时显示广播；格式：true/false")]
        public bool AnnounceOnClean { get; set; } = true;
        [Description("广播前缀；格式：支持游戏富文本的字符串")]
        public string BroadcastPrefix { get; set; } = "<color=yellow>[清洁]</color> ";
    }
    public class KeycardSystemConfig
    {
        [Description("是否启用感应卡系统；格式：true/false")]
        public bool Enabled { get; set; } = true;
    }

    public class PersonalizationConfig
    {
        [Description("语言代码；格式：语言标签字符串，例如 zh-cn、en-us")]
        public string Language { get; set; } = "zh-cn";
        [Description("是否启用附加调试信息；格式：true/false，仅供开发使用")]
        public bool ShowDebugInfo { get; set; } = false;
    }

    public class SCP3114Config
    {
        [Description("是否启用 SCP-3114 替换；格式：true/false")]
        public bool Enabled { get; set; } = true;
        [Description("触发替换的最少在线人数；格式：非负整数")]
        public int MinPlayersToReplace { get; set; } = 20;
        [Description("广播持续时间；格式：非负整数秒，0 表示不显示")]
        public ushort BroadcastDuration { get; set; } = 10;
        [Description("替换成功时广播的文本；格式：支持游戏富文本的字符串")]
        public string BroadcastMessage { get; set; } = "";
    }
    public class SCPHealthPlusConfig
    {
        [Description("是否启用 SCP 脱战静止回血；格式：true/false")]
        public bool Enabled { get; set; } = true;
        [Description("恢复延迟时间；格式：非负浮点数秒")]
        public float RecoveryDelaySeconds { get; set; } = 20f;
        [Description("恢复间隔时间；格式：非负浮点数秒")]
        public float RecoveryIntervalSeconds { get; set; } = 0.2f;
        [Description("每次恢复的血量；格式：非负浮点数")]
        public float RecoveryAmountPerInterval { get; set; } = 0.5f;
        [Description("移动阈值的平方；格式：非负浮点数")]
        public float MovementThresholdSquared { get; set; } = 0.01f;

    }

    public class LightContainmentGuardConfig
    {
        [Description("是否启用轻收容区守护系统；格式：true/false")]
        public bool Enabled { get; set; } = true;

        [Description("回合开始后限制 SCP 使用轻收容区电梯的时长；格式：非负秒数")]
        public float DurationSeconds { get; set; } = 420f;

        [Description("解锁后广播持续时间；格式：非负整数秒，0 表示不显示")]
        public ushort BroadcastDuration { get; set; } = 10;

        [Description("解锁后发送给轻收容区玩家的广播；格式：支持游戏富文本的字符串")]
        public string BroadcastMessage { get; set; } = "<color=yellow>[轻收容区守护] SCP 电梯权限已解锁。</color>";

        [Description("发给SCP玩家的广播；格式同上")]
        public ushort SCPBroadcastDuration { get; set; } = 10;

        [Description("电梯锁定时SCP玩家收到的广播")]
        public string SCPBroadcastMessageLock { get; set; } = "<color=red>[SCP-079] 正在尝试破解轻收容区电梯权限。</color>";

        [Description("电梯解锁时SCP玩家收到的广播")]
        public string SCPBoradcastMessageUnlock { get; set; } = "<color=green>[SCP-079] 轻收容区电梯权限已被破解。</color>";

        [Description("守护程序灯光覆盖是否启用")]
        public bool LczHzChackPointLightColorOverride { get; set; } = true;
        [Description("守护程序生效时LCZHZ检查点灯光颜色；格式：HTML 颜色名或十六进制颜色值，例如 #FFFFFF")]
        public string LczHzChackPointLockColor { get; set; } = "#FFFFFF";
        [Description("守护程序失效时LCZHZ检查点灯光颜色；格式：HTML 颜色名或十六进制颜色值，例如 #FFFFFF")]
        public string LczHzChackPointUnlockColor { get; set; } = "#FFFFFF";
    }

    public class PlayerNameDisplayConfig
    {
        [Description("是否启用玩家名称 UI；格式：true/false")]
        public bool Enabled { get; set; } = true;

        [Description("文本颜色；格式：HTML 颜色名或十六进制颜色值，例如 #FFFFFF")]
        public string Color { get; set; } = "#FFFFFF";
        [Description("水平偏移；格式：Hint X 坐标整数")]
        public int XPosition { get; set; } = 0;

        [Description("垂直偏移；格式：Hint Y 坐标整数")]
        public int YPosition { get; set; } = 1400;

        [Description("刷新频率；格式：正数秒")]
        public float RefreshInterval { get; set; } = 0.25f;

        [Description("是否显示阵营生还人数或 SCP 状态")]
        public bool ShowTeamStatus { get; set; } = true;

        [Description("队伍状态 HUD 的 RueI 纵坐标，范围 0 到 1000")]
        public int TeamStatusYPosition { get; set; } = 275;
    }

    public class PlayerProgressionConfig
    {
        [Description("用于连接 SQL Server 的环境变量名，优先于下方连接字符串")]
        public string ConnectionStringEnvironmentVariable { get; set; } = "CSARCH_SQL_CONNECTION_STRING";

        [Description("SQL Server 连接字符串。留空时可从环境变量读取")]
        public string ConnectionString { get; set; } = string.Empty;

        [Description("是否从数据库读取 Steam 玩家徽章")]
        public bool DatabaseBadgesEnabled { get; set; } = true;

        [Description("允许数据库授予的原版远程管理组名称。空列表表示不授予数据库管理员权限")]
        public List<string> AllowedDatabaseRemoteAdminGroups { get; set; } = new List<string>();
    }
}
