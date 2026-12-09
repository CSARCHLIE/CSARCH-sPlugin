using System;
using System.Data.Odbc;
class Probe {
 public static int Main(string[] args) {
  try {
   var cs = new OdbcConnectionStringBuilder { Driver = "ODBC Driver 18 for SQL Server" };
   cs["Server"] = args[0]; cs["Database"] = "SITE27"; cs["Encrypt"] = "Strict";
   cs["ServerCertificate"] = @"C:\Users\CSARC\Documents\SITE27-Access\SITE27-SQL.cer";
   cs["Trusted_Connection"] = "Yes";
   using (var conn = new OdbcConnection(cs.ConnectionString)) conn.Open();
   return 0;
  } catch (Exception ex) { Console.WriteLine(ex); return 1; }
 }
}
