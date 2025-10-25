using System;
using System.Collections.Concurrent;
using Microsoft.Data.Sqlite;
using System.Threading.Tasks;
using System.Threading;

namespace SecureChat.Client.Services
{
    public class DbConnectionPool : IDisposable
    {
        private static readonly Lazy<DbConnectionPool> _instance = new(() => new DbConnectionPool(5));
        public static DbConnectionPool Instance => _instance.Value;

        private readonly ConcurrentDictionary<string, ConcurrentQueue<SqliteConnection>> _pools = new();
        private readonly ConcurrentDictionary<string, SemaphoreSlim> _semaphores = new();
        private readonly int _maxPoolSize;
        private bool _disposed;

        public DbConnectionPool(int maxPoolSize = 5)
        {
            _maxPoolSize = maxPoolSize;
        }

        public async Task<SqliteConnection> GetConnectionAsync(string dbPath)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DbConnectionPool));

            var semaphore = _semaphores.GetOrAdd(dbPath, _ => new SemaphoreSlim(_maxPoolSize, _maxPoolSize));
            await semaphore.WaitAsync();

            try
            {
                var pool = _pools.GetOrAdd(dbPath, _ => new ConcurrentQueue<SqliteConnection>());

                if (pool.TryDequeue(out var connection))
                {
                    // Test the connection before returning it
                    try
                    {
                        await connection.OpenAsync();
                        using var cmd = connection.CreateCommand();
                        cmd.CommandText = "SELECT 1";
                        await cmd.ExecuteScalarAsync();
                        return connection;
                    }
                    catch
                    {
                        await SafeDisposeConnectionAsync(connection);
                    }
                }

                // Create new connection if none available or if existing was invalid
                connection = new SqliteConnection($"Data Source={dbPath}");
                await connection.OpenAsync();
                return connection;
            }
            catch
            {
                semaphore.Release();
                throw;
            }
        }

        public async Task ReleaseConnectionAsync(string dbPath, SqliteConnection connection)
        {
            if (_disposed || connection == null)
                return;

            var pool = _pools.GetOrAdd(dbPath, _ => new ConcurrentQueue<SqliteConnection>());
            pool.Enqueue(connection);
            
            if (_semaphores.TryGetValue(dbPath, out var semaphore))
            {
                semaphore.Release();
            }
        }

        public async Task ClearPoolAsync(string dbPath)
        {
            if (_pools.TryRemove(dbPath, out var pool))
            {
                while (pool.TryDequeue(out var connection))
                {
                    await SafeDisposeConnectionAsync(connection);
                }
            }

            if (_semaphores.TryRemove(dbPath, out var semaphore))
            {
                semaphore.Dispose();
            }
        }

        private static async Task SafeDisposeConnectionAsync(SqliteConnection connection)
        {
            if (connection == null)
                return;

            try
            {
                await connection.CloseAsync();
                connection.Dispose();
            }
            catch
            {
                // Ignore disposal errors
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;

            foreach (var pool in _pools.Values)
            {
                while (pool.TryDequeue(out var connection))
                {
                    connection.Dispose();
                }
            }

            foreach (var semaphore in _semaphores.Values)
            {
                semaphore.Dispose();
            }

            _pools.Clear();
            _semaphores.Clear();
        }
    }
}