using System;
using System.Data.Odbc;
class Probe {
 public static int Main(string[] args) {
  try {
   Console.WriteLine(typeof(OdbcConnection).Assembly.Location);
   var cs = new OdbcConnectionStringBuilder {
    Driver = "ODBC Driver 18 for SQL Server",
    ["Server"] = args[0], ["Database"] = "SITE27",
    ["Encrypt"] = "Strict", ["ServerCertificate"] = @"C:\Users\CSARC\Documents\SITE27-Access\SITE27-SQL.cer",
    ["Trusted_Connection"] = "Yes"
   };
   using (var conn = new OdbcConnection(cs.ConnectionString)) conn.Open();
   return 0;
  } catch (Exception ex) { Console.WriteLine(ex); return 1; }
 }
}
