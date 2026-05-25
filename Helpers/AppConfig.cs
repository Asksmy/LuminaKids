using System;
using System.IO;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace LuminaKids.Helpers
{
    /// <summary>
    /// Configuración global. ConnStr ahora es un campo (no const) y se puede
    /// sobreescribir poniendo un archivo "appconfig.json" al lado del ejecutable:
    ///
    ///   { "ConnStr": "Server=OTRA_MAQUINA\\SQLEXPRESS;Database=LuminaKids;..." }
    ///
    /// Útil para que otra persona corra la app sin recompilar.
    /// Si el archivo no existe, se usa el default (tu instancia local).
    /// </summary>
    public static class AppConfig
    {
        public static string ConnStr { get; private set; } =
            "Server=localhost\\rkxz;Database=LuminaKids;" +
            "Trusted_Connection=True;TrustServerCertificate=True;" +
            "Connect Timeout=10;";

        // SMTP config — mutable at runtime via config
        public static string SmtpHost { get; set; } = "smtp.gmail.com";
        public static int SmtpPort { get; set; } = 587;
        public static string SmtpUser { get; set; } = "stevenabrahan7@gmail.com";
        public static string SmtpPass { get; set; } = ""; // App Password de Google aquí cuando lo configures
        public static bool SmtpEnabled { get; set; } = false;

        static AppConfig()
        {
            TryLoadOverride();
            AutoDetectAndInitialize();
        }

        private static void TryLoadOverride()
        {
            try
            {
                // 1. Intentamos cargar desde dbserver.txt o dbconfig.txt que contiene solo el nombre del servidor
                string serverPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dbserver.txt");
                if (!File.Exists(serverPath))
                    serverPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dbconfig.txt");

                if (File.Exists(serverPath))
                {
                    string serverName = File.ReadAllText(serverPath).Trim();
                    if (!string.IsNullOrWhiteSpace(serverName))
                    {
                        ConnStr = $"Server={serverName};Database=LuminaKids;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=10;";
                        return;
                    }
                }

                // 2. Si no hay server override sencillo, intentamos appconfig.json con cadena de conexión completa
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appconfig.json");
                if (!File.Exists(path)) return;
                using var stream = File.OpenRead(path);
                using var doc = JsonDocument.Parse(stream);
                
                if (doc.RootElement.TryGetProperty("ConnStr", out var s) && s.ValueKind == JsonValueKind.String)
                {
                    var cs = s.GetString();
                    if (!string.IsNullOrWhiteSpace(cs)) ConnStr = cs!;
                }

                if (doc.RootElement.TryGetProperty("SmtpHost", out var h) && h.ValueKind == JsonValueKind.String)
                    SmtpHost = h.GetString() ?? SmtpHost;

                if (doc.RootElement.TryGetProperty("SmtpPort", out var p))
                {
                    if (p.ValueKind == JsonValueKind.Number) SmtpPort = p.GetInt32();
                    else if (p.ValueKind == JsonValueKind.String && int.TryParse(p.GetString(), out int pVal)) SmtpPort = pVal;
                }

                if (doc.RootElement.TryGetProperty("SmtpUser", out var u) && u.ValueKind == JsonValueKind.String)
                    SmtpUser = u.GetString() ?? SmtpUser;

                if (doc.RootElement.TryGetProperty("SmtpPass", out var pa) && pa.ValueKind == JsonValueKind.String)
                    SmtpPass = pa.GetString() ?? SmtpPass;

                if (doc.RootElement.TryGetProperty("SmtpEnabled", out var e))
                {
                    if (e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.False) SmtpEnabled = e.GetBoolean();
                    else if (e.ValueKind == JsonValueKind.String && bool.TryParse(e.GetString(), out bool eVal)) SmtpEnabled = eVal;
                }
            }
            catch { /* archivo malformado → seguimos con el default */ }
        }

        private static void AutoDetectAndInitialize()
        {
            // 1. If we can connect to the current ConnStr, we are completely fine!
            if (ProbeConnection(ConnStr))
            {
                return;
            }

            // 2. The current ConnStr failed. Let's try to find a working SQL Server instance
            string[] commonServers = {
                "(localdb)\\MSSQLLocalDB",
                "localhost\\SQLEXPRESS",
                "localhost\\STEVEN",
                "localhost",
                "."
            };

            string? workingServer = null;

            // First round: check if any server already has the LuminaKids database
            foreach (var server in commonServers)
            {
                string connStr = $"Server={server};Database=LuminaKids;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=2;";
                if (ProbeConnection(connStr))
                {
                    workingServer = server;
                    ConnStr = connStr;
                    break;
                }
            }

            // Second round: if no server has the database, find an online server where we can create it
            if (workingServer == null)
            {
                foreach (var server in commonServers)
                {
                    // Test connection to 'master' database on this server
                    string testMasterConn = $"Server={server};Database=master;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=2;";
                    if (ProbeConnection(testMasterConn))
                    {
                        workingServer = server;
                        break;
                    }
                }

                if (workingServer != null)
                {
                    // We found an online SQL Server! Let's set up the connection string
                    ConnStr = $"Server={workingServer};Database=LuminaKids;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=10;";

                    // Try to automatically create and initialize the database!
                    TryCreateAndInitializeDatabase(workingServer);
                }
            }

            // 3. If we found a working server, let's persist it to dbserver.txt so we don't have to probe next time
            if (workingServer != null)
            {
                try
                {
                    string serverPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dbserver.txt");
                    File.WriteAllText(serverPath, workingServer);
                }
                catch { /* Ignore writing errors */ }
            }
        }

        private static bool ProbeConnection(string connStr)
        {
            try
            {
                using var conn = new SqlConnection(connStr);
                conn.Open();
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void TryCreateAndInitializeDatabase(string serverName)
        {
            try
            {
                // We check standard paths where SQL script could be located relative to base directory
                string[] possibleScriptPaths = {
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SQL", "LuminaKids.sql"),
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LuminaKids.sql"),
                    // In development relative paths
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "SQL", "LuminaKids.sql"),
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "SQL", "LuminaKids.sql"),
                };

                string? scriptPath = null;
                foreach (var path in possibleScriptPaths)
                {
                    if (File.Exists(path))
                    {
                        scriptPath = path;
                        break;
                    }
                }

                if (scriptPath != null)
                {
                    string masterConnStr = $"Server={serverName};Database=master;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=30;";
                    string script = File.ReadAllText(scriptPath);
                    
                    // Split the script by GO to execute each batch separately
                    string[] batches = System.Text.RegularExpressions.Regex.Split(
                        script,
                        @"^\s*GO\s*$",
                        System.Text.RegularExpressions.RegexOptions.Multiline | System.Text.RegularExpressions.RegexOptions.IgnoreCase
                    );

                    using (var conn = new SqlConnection(masterConnStr))
                    {
                        conn.Open();

                        foreach (var batch in batches)
                        {
                            if (string.IsNullOrWhiteSpace(batch)) continue;

                            using (var cmd = new SqlCommand(batch, conn))
                            {
                                cmd.CommandTimeout = 90; // Large timeout for tables/SP/seed creation
                                cmd.ExecuteNonQuery();
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                try
                {
                    var logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "db_init_error.log");
                    File.WriteAllText(logPath, $"Error initializing database on {serverName}:\n{ex.ToString()}");
                }
                catch { }
            }
        }
    }
}
