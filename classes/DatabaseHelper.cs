using System.Data;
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
    }
}