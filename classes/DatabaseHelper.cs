using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes
{
    public static class DatabaseHelper
    {
        private sealed class NullDisposable : IDisposable
        {
            public static readonly NullDisposable Instance = new();
            public void Dispose() { }
        }

        private sealed class CommandCancellationScope : IDisposable
        {
            private readonly object syncLock = new();
            private readonly SqlCommand command;
            private readonly CancellationTokenRegistration registration;
            private bool disposed;

            public CommandCancellationScope(SqlCommand command, CancellationToken cancellationToken)
            {
                this.command = command;
                registration = cancellationToken.Register(static state =>
                {
                    var scope = (CommandCancellationScope)state!;
                    ThreadPool.QueueUserWorkItem(static item => ((CommandCancellationScope)item!).CancelIfActive(), scope);
                }, this);
            }

            private void CancelIfActive()
            {
                lock (syncLock)
                {
                    if (disposed)
                        return;

                    TryCancelCommand(command);
                }
            }

            public void Dispose()
            {
                registration.Dispose();
                lock (syncLock)
                {
                    disposed = true;
                }
            }
        }

        internal static IDisposable RegisterCommandCancellation(
            SqlCommand command,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled)
                return NullDisposable.Instance;

            return new CommandCancellationScope(command, cancellationToken);
        }

        internal static bool IsCancellationException(Exception ex, CancellationToken cancellationToken)
        {
            return ex is OperationCanceledException ||
                   (cancellationToken.IsCancellationRequested &&
                    (ex is SqlException || ex is InvalidOperationException));
        }

        private static void TryCancelCommand(SqlCommand command)
        {
            try
            {
                command.Cancel();
            }
            catch
            {
                // Command or connection may already be closed or disposed.
            }
        }
        // SELECT
        public static DataTable ExecuteQuery(
            string query,
            params SqlParameter[] parameters)
        {
            using var connection =
                DatabaseConnection.GetConnection();

            using var command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(parameters);

            using var adapter =
                new SqlDataAdapter(command);

            DataTable table = new DataTable();

            connection.Open();
            adapter.Fill(table);

            return table;
        }

        // ASYNC SELECT with cooperative CancellationToken support
        public static async Task<DataTable> ExecuteQueryAsync(
            string query,
            CancellationToken cancellationToken = default,
            params SqlParameter[] parameters)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await using var connection =
                DatabaseConnection.GetConnection();

            await using var command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(parameters);

            try
            {
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

                using var cancelScope = RegisterCommandCancellation(command, cancellationToken);

                await using var reader =
                    await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);

                DataTable table = new DataTable();

                for (int i = 0; i < reader.FieldCount; i++)
                {
                    string colName = reader.GetName(i);
                    if (string.IsNullOrEmpty(colName))
                        colName = $"Column{i}";

                    Type fieldType = reader.GetFieldType(i) ?? typeof(object);
                    table.Columns.Add(colName, fieldType);
                }

                object[] values = new object[reader.FieldCount];
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    reader.GetValues(values);
                    table.Rows.Add(values);
                }

                return table;
            }
            catch (Exception ex) when (IsCancellationException(ex, cancellationToken))
            {
                if (ex is OperationCanceledException)
                    throw;

                throw new OperationCanceledException("The database query was cancelled.", ex, cancellationToken);
            }
        }

        // INSERT, UPDATE, DELETE
        public static int ExecuteNonQuery(
            string query,
            params SqlParameter[] parameters)
        {
            using var connection =
                DatabaseConnection.GetConnection();

            using var command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(parameters);

            connection.Open();

            return command.ExecuteNonQuery();
        }

        // ASYNC INSERT, UPDATE, DELETE
        public static async Task<int> ExecuteNonQueryAsync(
            string query,
            CancellationToken cancellationToken = default,
            params SqlParameter[] parameters)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await using var connection =
                DatabaseConnection.GetConnection();

            await using var command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(parameters);

            try
            {
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

                using var cancelScope = RegisterCommandCancellation(command, cancellationToken);

                return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (IsCancellationException(ex, cancellationToken))
            {
                if (ex is OperationCanceledException)
                    throw;

                throw new OperationCanceledException("The database command was cancelled.", ex, cancellationToken);
            }
        }

        // COUNT, SUM, AVG, Single Value
        public static object? ExecuteScalar(
            string query,
            params SqlParameter[] parameters)
        {
            using var connection =
                DatabaseConnection.GetConnection();

            using var command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(parameters);

            connection.Open();

            return command.ExecuteScalar();
        }

        // ASYNC COUNT, SUM, AVG, Single Value
        public static async Task<object?> ExecuteScalarAsync(
            string query,
            CancellationToken cancellationToken = default,
            params SqlParameter[] parameters)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await using var connection =
                DatabaseConnection.GetConnection();

            await using var command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(parameters);

            try
            {
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

                using var cancelScope = RegisterCommandCancellation(command, cancellationToken);

                return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (IsCancellationException(ex, cancellationToken))
            {
                if (ex is OperationCanceledException)
                    throw;

                throw new OperationCanceledException("The database query was cancelled.", ex, cancellationToken);
            }
        }
    }
}