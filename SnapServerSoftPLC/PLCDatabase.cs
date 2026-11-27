using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.IO;

namespace SnapServerSoftPLC
{
    public class PLCDatabase : IDisposable
    {
        private readonly string connectionString;
        private SqliteConnection? connection;

        public PLCDatabase(string databasePath = "plc_config.db")
        {
            connectionString = $"Data Source={databasePath}";
            InitializeDatabase();
        }

        private void InitializeDatabase()
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();

            // Create ServerConfig table
            var createServerConfigTable = @"
                CREATE TABLE IF NOT EXISTS ServerConfig (
                    Id INTEGER PRIMARY KEY,
                    Port INTEGER NOT NULL DEFAULT 102,
                    AutoStart BOOLEAN NOT NULL DEFAULT 0,
                    ServerName TEXT NOT NULL DEFAULT 'Snap7 Soft PLC',
                    BindAddress TEXT NOT NULL DEFAULT '0.0.0.0',
                    Rack INTEGER NOT NULL DEFAULT 0,
                    Slot INTEGER NOT NULL DEFAULT 1,
                    LastModified DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
                );";

            // Create DataBlocks table
            var createDataBlocksTable = @"
                CREATE TABLE IF NOT EXISTS DataBlocks (
                    Number INTEGER PRIMARY KEY,
                    Name TEXT NOT NULL,
                    Size INTEGER NOT NULL,
                    Comment TEXT,
                    IsRegistered BOOLEAN NOT NULL DEFAULT 0,
                    CreatedDate DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    LastModified DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    SimEnabled BOOLEAN NOT NULL DEFAULT 1
                );";

            // Create Variables table
            var createVariablesTable = @"
                CREATE TABLE IF NOT EXISTS Variables (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    DBNumber INTEGER NOT NULL,
                    Name TEXT NOT NULL,
                    DataType TEXT NOT NULL,
                    Offset INTEGER NOT NULL,
                    BitOffset INTEGER NOT NULL DEFAULT 0,
                    Value TEXT,
                    Comment TEXT,
                    CreatedDate DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    LastModified DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    SimMode TEXT NOT NULL DEFAULT 'None',
                    SimMin REAL NOT NULL DEFAULT 0,
                    SimMax REAL NOT NULL DEFAULT 100,
                    SimStep REAL NOT NULL DEFAULT 1,
                    SimIntervalMs INTEGER NOT NULL DEFAULT 1000,
                    SimPeriodSec REAL NOT NULL DEFAULT 10,
                    SimPhase REAL NOT NULL DEFAULT 0,
                    FOREIGN KEY (DBNumber) REFERENCES DataBlocks (Number) ON DELETE CASCADE,
                    UNIQUE(DBNumber, Name)
                );";

            // Create indexes for better performance
            var createIndexes = @"
                CREATE INDEX IF NOT EXISTS idx_variables_db ON Variables(DBNumber);
                CREATE INDEX IF NOT EXISTS idx_variables_name ON Variables(DBNumber, Name);";

            using var command = new SqliteCommand(createServerConfigTable, connection);
            command.ExecuteNonQuery();

            command.CommandText = createDataBlocksTable;
            command.ExecuteNonQuery();

            command.CommandText = createVariablesTable;
            command.ExecuteNonQuery();

            command.CommandText = createIndexes;
            command.ExecuteNonQuery();

            // Perform database migration for new columns
            MigrateDatabase();

            // Insert default server config if not exists (after migration)
            command.CommandText = @"
                INSERT OR IGNORE INTO ServerConfig (Id, Port, AutoStart, ServerName, BindAddress, Rack, Slot) 
                VALUES (1, 102, 0, 'Snap7 Soft PLC', '0.0.0.0', 0, 1);";
            command.ExecuteNonQuery();
        }

        private SqliteConnection GetConnection()
        {
            if (connection == null || connection.State != System.Data.ConnectionState.Open)
            {
                connection?.Dispose();
                connection = new SqliteConnection(connectionString);
                connection.Open();
            }
            return connection;
        }

        private void MigrateDatabase()
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();

            // Check if new ServerConfig columns exist, if not add them
            var checkServerColumns = @"
                SELECT COUNT(*) as count 
                FROM pragma_table_info('ServerConfig') 
                WHERE name IN ('BindAddress', 'Rack', 'Slot')";

            using var checkServerCommand = new SqliteCommand(checkServerColumns, connection);
            var existingServerColumns = Convert.ToInt32(checkServerCommand.ExecuteScalar());

            if (existingServerColumns < 3)
            {
                try
                {
                    // Add missing ServerConfig columns
                    var alterServerCommands = new[]
                    {
                        "ALTER TABLE ServerConfig ADD COLUMN BindAddress TEXT DEFAULT '0.0.0.0'",
                        "ALTER TABLE ServerConfig ADD COLUMN Rack INTEGER DEFAULT 0", 
                        "ALTER TABLE ServerConfig ADD COLUMN Slot INTEGER DEFAULT 1"
                    };

                    foreach (var alterCommand in alterServerCommands)
                    {
                        try
                        {
                            using var command = new SqliteCommand(alterCommand, connection);
                            command.ExecuteNonQuery();
                        }
                        catch (SqliteException ex)
                        {
                            // Column might already exist, continue
                            if (!ex.Message.Contains("duplicate column name"))
                            {
                                throw;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"ServerConfig migration warning: {ex.Message}");
                }
            }

            // Check if BitOffset column exists in Variables table, if not add it
            var checkVariableColumns = @"
                SELECT COUNT(*) as count 
                FROM pragma_table_info('Variables') 
                WHERE name = 'BitOffset'";

            using var checkVariableCommand = new SqliteCommand(checkVariableColumns, connection);
            var hasBitOffset = Convert.ToInt32(checkVariableCommand.ExecuteScalar()) > 0;

            if (!hasBitOffset)
            {
                try
                {
                    using var command = new SqliteCommand("ALTER TABLE Variables ADD COLUMN BitOffset INTEGER NOT NULL DEFAULT 0", connection);
                    command.ExecuteNonQuery();
                    System.Diagnostics.Debug.WriteLine("Added BitOffset column to Variables table");
                }
                catch (SqliteException ex)
                {
                    // Column might already exist, continue
                    if (!ex.Message.Contains("duplicate column name"))
                    {
                        System.Diagnostics.Debug.WriteLine($"BitOffset migration warning: {ex.Message}");
                    }
                }
            }

            // Simulation columns (added for counter/random/waveform variables)
            EnsureColumn(connection, "Variables", "SimMode", "TEXT NOT NULL DEFAULT 'None'");
            EnsureColumn(connection, "Variables", "SimMin", "REAL NOT NULL DEFAULT 0");
            EnsureColumn(connection, "Variables", "SimMax", "REAL NOT NULL DEFAULT 100");
            EnsureColumn(connection, "Variables", "SimStep", "REAL NOT NULL DEFAULT 1");
            EnsureColumn(connection, "Variables", "SimIntervalMs", "INTEGER NOT NULL DEFAULT 1000");
            EnsureColumn(connection, "Variables", "SimPeriodSec", "REAL NOT NULL DEFAULT 10");
            EnsureColumn(connection, "Variables", "SimPhase", "REAL NOT NULL DEFAULT 0");
            EnsureColumn(connection, "DataBlocks", "SimEnabled", "BOOLEAN NOT NULL DEFAULT 1");
        }

        private static void EnsureColumn(SqliteConnection connection, string table, string column, string definition)
        {
            using var check = new SqliteCommand(
                $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = @column", connection);
            check.Parameters.AddWithValue("@column", column);
            if (Convert.ToInt32(check.ExecuteScalar()) > 0)
                return;

            try
            {
                using var alter = new SqliteCommand($"ALTER TABLE {table} ADD COLUMN {column} {definition}", connection);
                alter.ExecuteNonQuery();
                System.Diagnostics.Debug.WriteLine($"Added {column} column to {table} table");
            }
            catch (SqliteException ex)
            {
                if (!ex.Message.Contains("duplicate column name"))
                {
                    System.Diagnostics.Debug.WriteLine($"{column} migration warning: {ex.Message}");
                }
            }
        }

        // Server Configuration Methods
        public void SaveServerConfig(int port, bool autoStart, string serverName, string bindAddress = "0.0.0.0", int rack = 0, int slot = 1)
        {
            using var connection = GetConnection();
            using var command = new SqliteCommand(@"
                INSERT OR REPLACE INTO ServerConfig (Id, Port, AutoStart, ServerName, BindAddress, Rack, Slot, LastModified) 
                VALUES (1, @port, @autoStart, @serverName, @bindAddress, @rack, @slot, CURRENT_TIMESTAMP)", connection);

            command.Parameters.AddWithValue("@port", port);
            command.Parameters.AddWithValue("@autoStart", autoStart);
            command.Parameters.AddWithValue("@serverName", serverName);
            command.Parameters.AddWithValue("@bindAddress", bindAddress);
            command.Parameters.AddWithValue("@rack", rack);
            command.Parameters.AddWithValue("@slot", slot);
            command.ExecuteNonQuery();
        }

        public (int port, bool autoStart, string serverName, string bindAddress, int rack, int slot) GetServerConfig()
        {
            using var connection = GetConnection();
            using var command = new SqliteCommand("SELECT Port, AutoStart, ServerName, BindAddress, Rack, Slot FROM ServerConfig WHERE Id = 1", connection);
            using var reader = command.ExecuteReader();

            if (reader.Read())
            {
                return (
                    reader.GetInt32(0), // Port
                    reader.GetBoolean(1), // AutoStart  
                    reader.GetString(2), // ServerName
                    reader.GetString(3), // BindAddress
                    reader.GetInt32(4), // Rack
                    reader.GetInt32(5)  // Slot
                );
            }
            return (102, false, "Snap7 Soft PLC", "0.0.0.0", 0, 1);
        }

        // DataBlock Methods
        public void SaveDataBlock(PLCDataBlock dataBlock)
        {
            using var connection = GetConnection();
            using var transaction = connection.BeginTransaction();

            try
            {
                // Insert or update DataBlock
                using var command = new SqliteCommand(@"
                    INSERT OR REPLACE INTO DataBlocks (Number, Name, Size, Comment, IsRegistered, SimEnabled, LastModified)
                    VALUES (@number, @name, @size, @comment, @isRegistered, @simEnabled, CURRENT_TIMESTAMP)", connection, transaction);

                command.Parameters.AddWithValue("@number", dataBlock.Number);
                command.Parameters.AddWithValue("@name", dataBlock.Name);
                command.Parameters.AddWithValue("@size", dataBlock.Size);
                command.Parameters.AddWithValue("@comment", dataBlock.Comment ?? "");
                command.Parameters.AddWithValue("@isRegistered", dataBlock.IsRegistered);
                command.Parameters.AddWithValue("@simEnabled", dataBlock.SimulationEnabled);
                command.ExecuteNonQuery();

                // Delete existing variables for this DB
                command.CommandText = "DELETE FROM Variables WHERE DBNumber = @number";
                command.Parameters.Clear();
                command.Parameters.AddWithValue("@number", dataBlock.Number);
                command.ExecuteNonQuery();

                // Insert variables
                foreach (var variable in dataBlock.Variables)
                {
                    SaveVariable(dataBlock.Number, variable, connection, transaction);
                }

                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

        private void SaveVariable(int dbNumber, PLCVariable variable, SqliteConnection connection, SqliteTransaction transaction)
        {
            using var command = new SqliteCommand(@"
                INSERT INTO Variables (DBNumber, Name, DataType, Offset, BitOffset, Value, Comment, LastModified,
                                       SimMode, SimMin, SimMax, SimStep, SimIntervalMs, SimPeriodSec, SimPhase)
                VALUES (@dbNumber, @name, @dataType, @offset, @bitOffset, @value, @comment, CURRENT_TIMESTAMP,
                        @simMode, @simMin, @simMax, @simStep, @simIntervalMs, @simPeriodSec, @simPhase)",
                connection, transaction);

            var sim = variable.Simulation ?? new VariableSimulation();

            command.Parameters.AddWithValue("@dbNumber", dbNumber);
            command.Parameters.AddWithValue("@name", variable.Name);
            command.Parameters.AddWithValue("@dataType", variable.DataType);
            command.Parameters.AddWithValue("@offset", variable.Offset);
            command.Parameters.AddWithValue("@bitOffset", variable.BitOffset);
            command.Parameters.AddWithValue("@value", variable.Value?.ToString() ?? "");
            command.Parameters.AddWithValue("@comment", variable.Comment ?? "");
            command.Parameters.AddWithValue("@simMode", sim.Mode.ToString());
            command.Parameters.AddWithValue("@simMin", sim.Min);
            command.Parameters.AddWithValue("@simMax", sim.Max);
            command.Parameters.AddWithValue("@simStep", sim.Step);
            command.Parameters.AddWithValue("@simIntervalMs", sim.IntervalMs);
            command.Parameters.AddWithValue("@simPeriodSec", sim.PeriodSec);
            command.Parameters.AddWithValue("@simPhase", sim.Phase);
            command.ExecuteNonQuery();
        }

        public void DeleteDataBlock(int dbNumber)
        {
            using var connection = GetConnection();
            using var command = new SqliteCommand("DELETE FROM DataBlocks WHERE Number = @number", connection);
            command.Parameters.AddWithValue("@number", dbNumber);
            command.ExecuteNonQuery();
        }

        public List<PLCDataBlock> LoadAllDataBlocks()
        {
            var dataBlocks = new List<PLCDataBlock>();
            using var connection = GetConnection();

            // Load DataBlocks
            using var command = new SqliteCommand(
                "SELECT Number, Name, Size, Comment, IsRegistered, SimEnabled FROM DataBlocks ORDER BY Number", connection);
            using var reader = command.ExecuteReader();

            var dbInfo = new List<(int number, string name, int size, string comment, bool isRegistered, bool simEnabled)>();
            while (reader.Read())
            {
                dbInfo.Add((
                    reader.GetInt32(0), // Number
                    reader.GetString(1), // Name
                    reader.GetInt32(2), // Size
                    reader.IsDBNull(3) ? "" : reader.GetString(3), // Comment
                    reader.GetBoolean(4), // IsRegistered
                    reader.IsDBNull(5) || reader.GetBoolean(5) // SimEnabled
                ));
            }
            reader.Close();

            // Load variables for each DataBlock
            foreach (var (number, name, size, comment, isRegistered, simEnabled) in dbInfo)
            {
                var dataBlock = new PLCDataBlock(number, size)
                {
                    Name = name,
                    Comment = comment,
                    IsRegistered = false, // Will be set to true when registered with server
                    SimulationEnabled = simEnabled
                };

                // Load variables (order by offset, then bit offset for proper addressing display)
                // Explicit column list: migrated databases append new columns in a different
                // physical order than freshly created ones, so positional SELECT * is unsafe.
                using var varCommand = new SqliteCommand(@"
                    SELECT Name, DataType, Offset, BitOffset, Value, Comment,
                           SimMode, SimMin, SimMax, SimStep, SimIntervalMs, SimPeriodSec, SimPhase
                    FROM Variables WHERE DBNumber = @dbNumber ORDER BY Offset, BitOffset", connection);
                varCommand.Parameters.AddWithValue("@dbNumber", number);
                using var varReader = varCommand.ExecuteReader();

                while (varReader.Read())
                {
                    var variable = new PLCVariable
                    {
                        Name = varReader.GetString(0),
                        DataType = varReader.GetString(1),
                        Offset = varReader.GetInt32(2),
                        BitOffset = varReader.IsDBNull(3) ? 0 : varReader.GetInt32(3),
                        Comment = varReader.IsDBNull(5) ? "" : varReader.GetString(5)
                    };

                    // Parse and set value based on data type
                    var valueStr = varReader.IsDBNull(4) ? "" : varReader.GetString(4);
                    variable.Value = ParseValueFromString(variable.DataType, valueStr);

                    var sim = new VariableSimulation
                    {
                        Mode = !varReader.IsDBNull(6) && Enum.TryParse(varReader.GetString(6), out SimulationMode mode)
                            ? mode : SimulationMode.None,
                        Min = varReader.IsDBNull(7) ? 0 : varReader.GetDouble(7),
                        Max = varReader.IsDBNull(8) ? 100 : varReader.GetDouble(8),
                        Step = varReader.IsDBNull(9) ? 1 : varReader.GetDouble(9),
                        IntervalMs = varReader.IsDBNull(10) ? 1000 : varReader.GetInt32(10),
                        PeriodSec = varReader.IsDBNull(11) ? 10 : varReader.GetDouble(11),
                        Phase = varReader.IsDBNull(12) ? 0 : varReader.GetDouble(12)
                    };
                    sim.NormalizeFor(variable.DataType);
                    variable.Simulation = sim;

                    dataBlock.Variables.Add(variable);
                }
                varReader.Close();

                dataBlocks.Add(dataBlock);
            }

            return dataBlocks;
        }

        private object ParseValueFromString(string dataType, string valueStr)
        {
            if (string.IsNullOrEmpty(valueStr))
                return GetDefaultValueForType(dataType);

            try
            {
                return dataType switch
                {
                    "BOOL" => bool.Parse(valueStr),
                    "BYTE" => byte.Parse(valueStr),
                    "WORD" => ushort.Parse(valueStr),
                    "DWORD" => uint.Parse(valueStr),
                    "INT" => short.Parse(valueStr),
                    "DINT" => int.Parse(valueStr),
                    "REAL" => float.Parse(valueStr),
                    "STRING" => valueStr,
                    _ => valueStr
                };
            }
            catch
            {
                return GetDefaultValueForType(dataType);
            }
        }

        private object GetDefaultValueForType(string dataType)
        {
            return dataType switch
            {
                "BOOL" => false,
                "BYTE" => (byte)0,
                "WORD" => (ushort)0,
                "DWORD" => (uint)0,
                "INT" => (short)0,
                "DINT" => 0,
                "REAL" => 0.0f,
                "STRING" => "",
                _ => false
            };
        }

        public void UpdateVariableValue(int dbNumber, string variableName, object value)
        {
            using var connection = GetConnection();
            using var command = new SqliteCommand(@"
                UPDATE Variables 
                SET Value = @value, LastModified = CURRENT_TIMESTAMP 
                WHERE DBNumber = @dbNumber AND Name = @name", connection);

            command.Parameters.AddWithValue("@value", value?.ToString() ?? "");
            command.Parameters.AddWithValue("@dbNumber", dbNumber);
            command.Parameters.AddWithValue("@name", variableName);
            command.ExecuteNonQuery();
        }

        /// <summary>
        /// Saves the current values (and waveform positions) of simulated variables in one transaction.
        /// Safe to call from a background thread: it uses its own connection, never the shared one.
        /// </summary>
        public void SaveSimulatedValues(IReadOnlyCollection<SimulatedValueSnapshot> values)
        {
            if (values.Count == 0) return;

            using var conn = new SqliteConnection(connectionString);
            conn.Open();
            using var transaction = conn.BeginTransaction();

            using var command = new SqliteCommand(@"
                UPDATE Variables SET Value = @value, SimPhase = @phase
                WHERE DBNumber = @dbNumber AND Name = @name", conn, transaction);
            var pValue = command.Parameters.Add("@value", SqliteType.Text);
            var pPhase = command.Parameters.Add("@phase", SqliteType.Real);
            var pDb = command.Parameters.Add("@dbNumber", SqliteType.Integer);
            var pName = command.Parameters.Add("@name", SqliteType.Text);

            foreach (var v in values)
            {
                pValue.Value = v.Value;
                pPhase.Value = v.Phase;
                pDb.Value = v.DbNumber;
                pName.Value = v.Name;
                command.ExecuteNonQuery();
            }

            transaction.Commit();
        }

        public void Dispose()
        {
            connection?.Dispose();
        }
    }

    /// <summary>A simulated variable's value at one moment, for periodic saving.</summary>
    public readonly record struct SimulatedValueSnapshot(int DbNumber, string Name, string Value, double Phase);
}