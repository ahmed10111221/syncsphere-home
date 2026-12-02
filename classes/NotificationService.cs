using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes
{
    public static class NotificationService
    {
        public static bool CreateNotification(
            int userID,
            string title,
            string message,
            string notificationType)
        {
            if (userID <= 0)
                return false;

            if (string.IsNullOrWhiteSpace(title) ||
                string.IsNullOrWhiteSpace(message) ||
                string.IsNullOrWhiteSpace(notificationType))
                return false;

            try
            {
                notificationType = notificationType.Trim();

                if (!IsNotificationEnabled(
                    userID, notificationType))
                {
                    return false;
                }

                int rows = DatabaseHelper.ExecuteNonQuery(

                    @"INSERT INTO dbo.Notifications
                      (
                          UserID,
                          Title,
                          Message,
                          NotificationType,
                          IsRead,
                          CreatedAt
                      )
                      VALUES
                      (
                          @UserID,
                          @Title,
                          @Message,
                          @NotificationType,
                          0,
                          SYSDATETIME()
                      )",

                    new SqlParameter(
                        "@UserID", userID),

                    new SqlParameter(
                        "@Title", title),

                    new SqlParameter(
                        "@Message", message),

                    new SqlParameter(
                        "@NotificationType",
                        notificationType)
                );

                return rows > 0;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "Notification Error: " + ex.Message
                );

                return false;
            }
        }

        private static bool IsNotificationEnabled(
            int userID,
            string notificationType)
        {
            string columnName;

            switch (notificationType.ToLowerInvariant())
            {
                case "security":
                    columnName = "SecurityAlerts";
                    break;

                case "device":
                case "lighting":
                    columnName = "DeviceNotifications";
                    break;

                case "automation":
                    columnName = "AutomationUpdates";
                    break;

                case "system":
                case "energy":
                    return true;

                default:
                    return false;
            }

            object? result =
                DatabaseHelper.ExecuteScalar(

                $@"SELECT {columnName}
                   FROM dbo.UserSettings
                   WHERE UserID = @UserID",

                new SqlParameter(
                    "@UserID", userID)
            );

            if (result == null ||
                result == DBNull.Value)
            {
                return false;
            }

            return Convert.ToBoolean(result);
        }

        public static int GetUnreadCount(int userID)
        {
            if (userID <= 0)
                return 0;

            object? result =
                DatabaseHelper.ExecuteScalar(

                @"SELECT COUNT(*)
                  FROM dbo.Notifications
                  WHERE UserID = @UserID
                    AND IsRead = 0",

                new SqlParameter(
                    "@UserID", userID)
            );

            return Convert.ToInt32(result);
        }
    }
}