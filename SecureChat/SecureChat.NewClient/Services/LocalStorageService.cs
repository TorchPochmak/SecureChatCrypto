using Microsoft.Data.Sqlite;
using SecureChat.Common.Models;
using SecureChat.NewClient.Crypto;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace SecureChat.NewClient.Services
{
    public class LocalStorageService
    {
        private static string EnsureUserDirectory(int userId)
        {
            var userDir = Path.Combine(AppConstants.ROOT_CLIENT_DATA, userId.ToString());
            Directory.CreateDirectory(userDir);
            return userDir;
        }

        private static string GetChatDbPath(int userId, int chatId)
        {
            var dir = EnsureUserDirectory(userId);
            return Path.Combine(dir, $"chat_{chatId}.db");
        }

        private static string GetChatsInfoDbPath(int userId)
        {
            var dir = EnsureUserDirectory(userId);
            return Path.Combine(dir, "chatsinfo.db");
        }

        private static async Task EnsureChatSchema(string dbPath)
        {
            var connection = await DbConnectionPool.Instance.GetConnectionAsync(dbPath);
            try
            {
                var cmd = connection.CreateCommand();
                cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS messages (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    from_id INTEGER NOT NULL,
    to_id INTEGER NOT NULL,
    chat_id INTEGER NOT NULL,
    data BLOB NOT NULL,
    data_type TEXT NULL,
    filename TEXT NULL,
    sent_at TEXT NOT NULL
);
";
                await cmd.ExecuteNonQueryAsync();
            }
            finally
            {
                await DbConnectionPool.Instance.ReleaseConnectionAsync(dbPath, connection);
            }
        }

        private static async Task EnsureChatsInfoSchema(string dbPath)
        {
            var connection = await DbConnectionPool.Instance.GetConnectionAsync(dbPath);
            try
            {
                var cmd = connection.CreateCommand();
                cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS ChatInfo (
    chat_id INTEGER PRIMARY KEY,
    algorithm TEXT NOT NULL,
    padding_mode TEXT NOT NULL,
    cipher_mode TEXT NOT NULL,
    private_key TEXT NOT NULL,
    chat_name TEXT NOT NULL DEFAULT '',
    creator_id INTEGER NOT NULL DEFAULT 0,
    state INTEGER NOT NULL DEFAULT 0,
    public_key TEXT
);";
                await cmd.ExecuteNonQueryAsync();
            }
            finally
            {
                await DbConnectionPool.Instance.ReleaseConnectionAsync(dbPath, connection);
            }
        }

        public static async Task SaveMessageAsync(int userId, MessageRecord record)
        {
            var dbPath = GetChatDbPath(userId, record.ChatId);
            await EnsureChatSchema(dbPath);
            var connection = await DbConnectionPool.Instance.GetConnectionAsync(dbPath);
            try
            {
                var cmd = connection.CreateCommand();
                cmd.CommandText = @"
INSERT INTO messages (from_id, to_id, chat_id, data, data_type, filename, sent_at)
VALUES ($from_id, $to_id, $chat_id, $data, $data_type, $filename, $sent_at);
";
                cmd.Parameters.AddWithValue("$from_id", record.FromId);
                cmd.Parameters.AddWithValue("$to_id", record.ToId);
                cmd.Parameters.AddWithValue("$chat_id", record.ChatId);
                cmd.Parameters.AddWithValue("$data", record.Data ?? Array.Empty<byte>());
                cmd.Parameters.AddWithValue("$data_type", (object?)record.DataType ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$filename", (object?)record.FileName ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$sent_at", record.SentAt.ToString("o"));
                await cmd.ExecuteNonQueryAsync();
            }
            finally
            {
                await DbConnectionPool.Instance.ReleaseConnectionAsync(dbPath, connection);
            }
        }

        public static async Task<List<MessageRecord>> GetMessagesAsync(int userId, int chatId, int count = 50)
        {
            var dbPath = GetChatDbPath(userId, chatId);
            await EnsureChatSchema(dbPath);
            var result = new List<MessageRecord>();
            var connection = await DbConnectionPool.Instance.GetConnectionAsync(dbPath);
            try
            {
                var cmd = connection.CreateCommand();
                cmd.CommandText = @"
SELECT from_id, to_id, chat_id, data, data_type, filename, sent_at
FROM messages
ORDER BY datetime(sent_at) DESC
LIMIT $count;
";
                cmd.Parameters.AddWithValue("$count", count);
                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    result.Add(new MessageRecord
                    {
                        FromId = reader.GetInt32(0),
                        ToId = reader.GetInt32(1),
                        ChatId = reader.GetInt32(2),
                        Data = (byte[])(reader.IsDBNull(3) ? Array.Empty<byte>() : (byte[])reader.GetValue(3)),
                        DataType = reader.IsDBNull(4) ? null : reader.GetString(4),
                        FileName = reader.IsDBNull(5) ? null : reader.GetString(5),
                        SentAt = DateTime.Parse(reader.GetString(6))
                    });
                }
                return result;
            }
            finally
            {
                await DbConnectionPool.Instance.ReleaseConnectionAsync(dbPath, connection);
            }
        }

        public static async Task SaveChatInfoAsync(int userId, ChatInfoRecord info)
        {
            var dbPath = GetChatsInfoDbPath(userId);
            await EnsureChatsInfoSchema(dbPath);
            var connection = await DbConnectionPool.Instance.GetConnectionAsync(dbPath);
            try
            {
                var cmd = connection.CreateCommand();
                cmd.CommandText = @"
INSERT INTO ChatInfo (chat_id, algorithm, padding_mode, cipher_mode, private_key, chat_name, creator_id, state, public_key)
VALUES ($chat_id, $algorithm, $padding_mode, $cipher_mode, $private_key, $chat_name, $creator_id, $state, $public_key)
ON CONFLICT(chat_id) DO UPDATE SET
    algorithm=excluded.algorithm,
    padding_mode=excluded.padding_mode,
    cipher_mode=excluded.cipher_mode,
    private_key=excluded.private_key,
    chat_name=excluded.chat_name,
    creator_id=excluded.creator_id,
    state=excluded.state,
    public_key=excluded.public_key;
";
                cmd.Parameters.AddWithValue("$chat_id", info.ChatId);
                cmd.Parameters.AddWithValue("$algorithm", info.Algorithm);
                cmd.Parameters.AddWithValue("$padding_mode", info.PaddingMode);
                cmd.Parameters.AddWithValue("$cipher_mode", info.CipherMode);
                cmd.Parameters.AddWithValue("$private_key", info.PrivateKey);
                cmd.Parameters.AddWithValue("$chat_name", info.ChatName ?? "");
                cmd.Parameters.AddWithValue("$creator_id", info.CreatorId);
                cmd.Parameters.AddWithValue("$state", (int)info.State);
                cmd.Parameters.AddWithValue("$public_key", info.PublicKey);
                await cmd.ExecuteNonQueryAsync();
            }
            catch(Exception ex)
            {
                
            }
            finally
            {
                await DbConnectionPool.Instance.ReleaseConnectionAsync(dbPath, connection);
            }
        }

        public static async Task DeleteChatInfoAsync(int userId, int chatId)
        {
            var dbPath = GetChatsInfoDbPath(userId);
            await EnsureChatsInfoSchema(dbPath);
            var connection = await DbConnectionPool.Instance.GetConnectionAsync(dbPath);
            try
            {
                var cmd = connection.CreateCommand();
                cmd.CommandText = "DELETE FROM ChatInfo WHERE chat_id=$chat_id;";
                cmd.Parameters.AddWithValue("$chat_id", chatId);
                await cmd.ExecuteNonQueryAsync();
            }
            finally
            {
                await DbConnectionPool.Instance.ReleaseConnectionAsync(dbPath, connection);
            }
        }

        public static async Task DeleteMessagesAsync(int userId, int chatId)
        {
            var dbPath = GetChatDbPath(userId, chatId);
            if (!File.Exists(dbPath)) return;

            try
            {
                var connection = await DbConnectionPool.Instance.GetConnectionAsync(dbPath);
                try
                {
                    var cmd = connection.CreateCommand();
                    cmd.CommandText = "DELETE FROM messages;";
                    await cmd.ExecuteNonQueryAsync();
                }
                finally
                {
                    await DbConnectionPool.Instance.ReleaseConnectionAsync(dbPath, connection);
                }
            }
            catch
            {
   
            }

            await DbConnectionPool.Instance.ClearPoolAsync(dbPath);

            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    if (attempt > 0)
                    {
                        await Task.Delay(100); 
                    }
                    File.Delete(dbPath);
                    break;
                }
                catch (IOException)
                {
                    continue;
                }
            }
        }

        public static async Task InitializeChatDatabase(int userId, int chatId)
        {
            var dbPath = GetChatDbPath(userId, chatId);
            await EnsureChatSchema(dbPath);
        }

        public static async Task<ChatInfoRecord?> GetChatInfoAsync(int userId, int chatId)
        {
            var dbPath = GetChatsInfoDbPath(userId);
            await EnsureChatsInfoSchema(dbPath);
            var connection = await DbConnectionPool.Instance.GetConnectionAsync(dbPath);
            try
            {
                var cmd = connection.CreateCommand();
                cmd.CommandText = @"
SELECT chat_id, algorithm, padding_mode, cipher_mode, private_key, chat_name, creator_id, state, public_key
FROM ChatInfo
WHERE chat_id=$chat_id;
";
                cmd.Parameters.AddWithValue("$chat_id", chatId);
                await using var reader = await cmd.ExecuteReaderAsync();
                var result = new List<ChatInfoRecord>();
                if (await reader.ReadAsync())
                {
                    result.Add(new ChatInfoRecord()
                    {
                        ChatId = reader.GetInt32(0),
                        Algorithm = reader.GetString(1),
                        PaddingMode = reader.GetString(2),
                        CipherMode = reader.GetString(3),
                        PrivateKey = reader.GetString(4),
                        ChatName = reader.GetString(5),
                        CreatorId = reader.GetInt32(6),
                        State = (ChatState)reader.GetInt32(7),
                        PublicKey = reader.GetString(8)
                    });
                }
                return result.FirstOrDefault();
            }
            finally
            {
                await DbConnectionPool.Instance.ReleaseConnectionAsync(dbPath, connection);
            }
        }

        public static async Task UpdateChatStateAsync(int userId, int chatId, ChatState state)
        {
            var dbPath = GetChatsInfoDbPath(userId);
            await EnsureChatsInfoSchema(dbPath);
            var connection = await DbConnectionPool.Instance.GetConnectionAsync(dbPath);
            try
            {
                var cmd = connection.CreateCommand();
                cmd.CommandText = "UPDATE ChatInfo SET state=$state WHERE chat_id=$chat_id;";
                cmd.Parameters.AddWithValue("$chat_id", chatId);
                cmd.Parameters.AddWithValue("$state", (int)state);
                await cmd.ExecuteNonQueryAsync();
            }
            finally
            {
                await DbConnectionPool.Instance.ReleaseConnectionAsync(dbPath, connection);
            }
        }
        private static string BigIntegerToBase64(BigInteger value)
        {
            var bytes = value.ToByteArray(isUnsigned: true, isBigEndian: true);
            return Convert.ToBase64String(bytes);
        }
        private static BigInteger Base64ToBigInteger(string base64)
        {
            var bytes = Convert.FromBase64String(base64);
            return new BigInteger(bytes, isUnsigned: true, isBigEndian: true);
        }
        public static async Task SavePublicKeyAsync(int userId, int chatId, string publicKey)
        {
            var result = await GetChatInfoAsync(userId, chatId);
            if (result == null)
                return;
            var dhGenerator = new DiffieHellmanGenerator(
                DiffieHellmanGenerator.Constants.DefaultPrime,
                DiffieHellmanGenerator.Constants.DefaultGenerator
            );
            var sessionNew = dhGenerator.GenerateSessionKey(Base64ToBigInteger(result.PrivateKey), Base64ToBigInteger(publicKey));
            var dbPath = GetChatsInfoDbPath(userId);
            await EnsureChatsInfoSchema(dbPath);
            var connection = await DbConnectionPool.Instance.GetConnectionAsync(dbPath);
            try
            {
                var cmd = connection.CreateCommand();
                cmd.CommandText = "UPDATE ChatInfo SET public_key=$public_key WHERE chat_id=$chat_id;";
                cmd.Parameters.AddWithValue("$chat_id", chatId);
                cmd.Parameters.AddWithValue("$public_key", BigIntegerToBase64(sessionNew));
                await cmd.ExecuteNonQueryAsync();
            }
            finally
            {
                await DbConnectionPool.Instance.ReleaseConnectionAsync(dbPath, connection);
            }
        }


    }
}
