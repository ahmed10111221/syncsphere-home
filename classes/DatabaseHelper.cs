using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes
{
    public static class DatabaseHelper
    {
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
            await using var connection =
                DatabaseConnection.GetConnection();

            await using var command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(parameters);

            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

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
            await using var connection =
                DatabaseConnection.GetConnection();

            await using var command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(parameters);

            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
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
            await using var connection =
                DatabaseConnection.GetConnection();

            await using var command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(parameters);

            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}