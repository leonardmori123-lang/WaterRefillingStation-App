using System;
using System.Data;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using System.Reflection;
using WaterRefillingStation.Security;

namespace WaterRefillingStation.Database
{
    public static class Db
    {
        private const string AppFolderName = "WaterRefillingStation";
        private const string DbFileName = "station.db";
        private const string SchemaResourceSuffix = "water_refilling_schema.sql";

        // First-run login only. Change it after the first login.
        private const string DefaultAdminUsername = "admin";
        private const string DefaultAdminPassword = "admin123";

        public static string DbPath { get; } = BuildDbPath();

        private static string BuildDbPath()
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppFolderName);
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, DbFileName);
        }

        private static string ConnectionString
        {
            get
            {
                var builder = new SQLiteConnectionStringBuilder
                {
                    DataSource = DbPath,
                    Version = 3,
                    ForeignKeys = true
                };
                return builder.ToString();
            }
        }

        public static SQLiteConnection GetConnection()
        {
            var conn = new SQLiteConnection(ConnectionString);
            conn.Open();
            return conn;
        }

        // Call once in Program.cs. Safe to run on every launch.
        public static void Initialize()
        {
            UpgradeSuppliesIfNeeded();
            UpgradeCustomersIfNeeded();

            using (SQLiteConnection conn = GetConnection())
            {
                using (SQLiteCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandText = ReadSchemaScript();
                    cmd.ExecuteNonQuery();
                }
                EnsureDefaultAdmin(conn);
            }
        }

        private static void UpgradeSuppliesIfNeeded()
        {
            if (!File.Exists(DbPath)) return;

            bool hasTable = false;
            bool hasPrice = false;
            bool hasIsActive = false;

            using (SQLiteConnection conn = GetConnection())
            using (SQLiteCommand cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA table_info(Supplies)";
                using (SQLiteDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        hasTable = true;
                        string col = Convert.ToString(reader["name"]);
                        if (string.Equals(col, "Price", StringComparison.OrdinalIgnoreCase))
                            hasPrice = true;
                        else if (string.Equals(col, "IsActive", StringComparison.OrdinalIgnoreCase))
                            hasIsActive = true;
                    }
                }
            }

            if (!hasTable || (hasPrice && hasIsActive)) return;

            string backupPath = DbPath + ".before-items.bak";
            if (!File.Exists(backupPath))
                File.Copy(DbPath, backupPath, false);

            using (SQLiteConnection conn = GetConnection())
            using (SQLiteTransaction tx = conn.BeginTransaction())
            {
                if (!hasPrice)
                {
                    using (SQLiteCommand cmd = conn.CreateCommand())
                    {
                        cmd.Transaction = tx;
                        cmd.CommandText = "ALTER TABLE Supplies ADD COLUMN Price REAL NOT NULL DEFAULT 0 CHECK (Price >= 0)";
                        cmd.ExecuteNonQuery();
                    }
                }

                if (!hasIsActive)
                {
                    using (SQLiteCommand cmd = conn.CreateCommand())
                    {
                        cmd.Transaction = tx;
                        cmd.CommandText = "ALTER TABLE Supplies ADD COLUMN IsActive INTEGER NOT NULL DEFAULT 1 CHECK (IsActive IN (0, 1))";
                        cmd.ExecuteNonQuery();
                    }
                }

                tx.Commit();
            }
        }

        // Older databases have no customer ID (Customers.Code). Add the column and give every existing
        // customer an ID such as C-0001. Names are left as they are. The schema script then adds the
        // unique index and the trigger that numbers new customers.
        private static void UpgradeCustomersIfNeeded()
        {
            if (!File.Exists(DbPath)) return;

            bool hasTable = false;
            bool hasCode = false;

            using (SQLiteConnection conn = GetConnection())
            using (SQLiteCommand cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA table_info(Customers)";
                using (SQLiteDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        hasTable = true;
                        if (string.Equals(Convert.ToString(reader["name"]), "Code", StringComparison.OrdinalIgnoreCase))
                            hasCode = true;
                    }
                }
            }

            if (!hasTable || hasCode) return;

            string backupPath = DbPath + ".before-customer-id.bak";
            if (!File.Exists(backupPath))
                File.Copy(DbPath, backupPath, false);

            using (SQLiteConnection conn = GetConnection())
            using (SQLiteTransaction tx = conn.BeginTransaction())
            {
                using (SQLiteCommand cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = "ALTER TABLE Customers ADD COLUMN Code TEXT";
                    cmd.ExecuteNonQuery();
                }

                using (SQLiteCommand cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText =
                        "UPDATE Customers SET Code = 'C-' || printf('%04d', CustomerID) WHERE Code IS NULL";
                    cmd.ExecuteNonQuery();
                }

                tx.Commit();
            }
        }

        private static string ReadSchemaScript()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            string resourceName = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith(SchemaResourceSuffix, StringComparison.OrdinalIgnoreCase));

            if (resourceName == null)
                throw new InvalidOperationException(
                    "water_refilling_schema.sql must have Build Action = Embedded Resource.");

            using (Stream stream = asm.GetManifestResourceStream(resourceName))
            using (var reader = new StreamReader(stream))
            {
                return reader.ReadToEnd();
            }
        }

        private static void EnsureDefaultAdmin(SQLiteConnection conn)
        {
            using (SQLiteCommand check = conn.CreateCommand())
            {
                check.CommandText = "SELECT COUNT(*) FROM Users";
                if (Convert.ToInt64(check.ExecuteScalar()) > 0) return;
            }

            using (SQLiteCommand insert = conn.CreateCommand())
            {
                insert.CommandText =
                    "INSERT INTO Users (Username, PasswordHash, FullName, Role) " +
                    "VALUES (@username, @hash, @fullName, 'Admin')";
                insert.Parameters.AddWithValue("@username", DefaultAdminUsername);
                insert.Parameters.AddWithValue("@hash", PasswordHasher.Hash(DefaultAdminPassword));
                insert.Parameters.AddWithValue("@fullName", "Administrator");
                insert.ExecuteNonQuery();
            }
        }

        // Always pass values as parameters, never build SQL by joining strings.
        // Example: Db.Query("SELECT * FROM Customers WHERE CustomerID = @id", ("@id", 5));

        public static int Execute(string sql, params (string Name, object Value)[] parameters)
        {
            using (SQLiteConnection conn = GetConnection())
                return Execute(conn, null, sql, parameters);
        }

        public static object Scalar(string sql, params (string Name, object Value)[] parameters)
        {
            using (SQLiteConnection conn = GetConnection())
                return Scalar(conn, null, sql, parameters);
        }

        public static DataTable Query(string sql, params (string Name, object Value)[] parameters)
        {
            using (SQLiteConnection conn = GetConnection())
                return Query(conn, null, sql, parameters);
        }

        // Runs an INSERT and returns the new row's ID.
        public static long Insert(string sql, params (string Name, object Value)[] parameters)
        {
            using (SQLiteConnection conn = GetConnection())
                return Insert(conn, null, sql, parameters);
        }

        /// <summary>
        /// Runs work inside a SQLite transaction. Commits when work returns true; rolls back on false or exception.
        /// </summary>
        public static bool RunInTransaction(Func<DbTransaction, bool> work)
        {
            using (SQLiteConnection conn = GetConnection())
            using (SQLiteTransaction tx = conn.BeginTransaction())
            {
                try
                {
                    bool commit = work(new DbTransaction(conn, tx));
                    if (commit)
                        tx.Commit();
                    else
                        tx.Rollback();
                    return commit;
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }

        /// <summary>
        /// Runs work inside a SQLite transaction, rolling back if an exception is thrown.
        /// </summary>
        public static void RunInTransaction(Action<DbTransaction> work)
        {
            RunInTransaction(tx =>
            {
                work(tx);
                return true;
            });
        }

        internal static int Execute(
            SQLiteConnection conn, SQLiteTransaction tx, string sql, (string Name, object Value)[] parameters)
        {
            using (SQLiteCommand cmd = CreateCommand(conn, tx, sql, parameters))
                return cmd.ExecuteNonQuery();
        }

        internal static object Scalar(
            SQLiteConnection conn, SQLiteTransaction tx, string sql, (string Name, object Value)[] parameters)
        {
            using (SQLiteCommand cmd = CreateCommand(conn, tx, sql, parameters))
            {
                object result = cmd.ExecuteScalar();
                return result == DBNull.Value ? null : result;
            }
        }

        internal static DataTable Query(
            SQLiteConnection conn, SQLiteTransaction tx, string sql, (string Name, object Value)[] parameters)
        {
            using (SQLiteCommand cmd = CreateCommand(conn, tx, sql, parameters))
            using (var adapter = new SQLiteDataAdapter(cmd))
            {
                var table = new DataTable();
                adapter.Fill(table);
                return table;
            }
        }

        internal static long Insert(
            SQLiteConnection conn, SQLiteTransaction tx, string sql, (string Name, object Value)[] parameters)
        {
            using (SQLiteCommand cmd = CreateCommand(conn, tx, sql, parameters))
                cmd.ExecuteNonQuery();
            return conn.LastInsertRowId;
        }

        private static SQLiteCommand CreateCommand(
            SQLiteConnection conn, SQLiteTransaction tx, string sql, (string Name, object Value)[] parameters)
        {
            SQLiteCommand cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            foreach (var p in parameters)
                cmd.Parameters.AddWithValue(p.Name, p.Value ?? DBNull.Value);
            return cmd;
        }

        public sealed class DbTransaction
        {
            private readonly SQLiteConnection conn;
            private readonly SQLiteTransaction tx;

            internal DbTransaction(SQLiteConnection conn, SQLiteTransaction tx)
            {
                this.conn = conn;
                this.tx = tx;
            }

            public int Execute(string sql, params (string Name, object Value)[] parameters)
                => Db.Execute(conn, tx, sql, parameters);

            public object Scalar(string sql, params (string Name, object Value)[] parameters)
                => Db.Scalar(conn, tx, sql, parameters);

            public DataTable Query(string sql, params (string Name, object Value)[] parameters)
                => Db.Query(conn, tx, sql, parameters);

            public long Insert(string sql, params (string Name, object Value)[] parameters)
                => Db.Insert(conn, tx, sql, parameters);
        }
    }
}