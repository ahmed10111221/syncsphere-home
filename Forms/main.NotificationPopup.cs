using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using WinFormsApp2.classes;

namespace WinFormsApp2
{
    public partial class main
    {
        private FlowLayoutPanel? notificationPopupList;

        private void InitializeNotificationPopup()
        {
            if (notificationPopupList != null)
                return;

            // Hide the old static notifications.
            foreach (Control control in pnlNotificationsMenu.Controls)
            {
                if (control != btnViewAllNotifications)
                {
                    control.Hide();
                }
            }

            // Popup title.
            Label title = new Label
            {
                Text = "Notifications",
                Font = new Font(
                    "Segoe UI", 11, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(15, 12)
            };

            pnlNotificationsMenu.Controls.Add(title);

            // Dynamic notifications container.
            notificationPopupList = new FlowLayoutPanel
            {
                Location = new Point(12, 45),

                Size = new Size(
                    pnlNotificationsMenu.ClientSize.Width - 24,
                    Math.Max(
                        60,
                        btnViewAllNotifications.Top - 55)
                ),

                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,

                BackColor = Color.Transparent,

                Anchor = AnchorStyles.Top |
                         AnchorStyles.Left |
                         AnchorStyles.Right |
                         AnchorStyles.Bottom
            };

            pnlNotificationsMenu.Controls.Add(
                notificationPopupList);

            notificationPopupList.BringToFront();

            btnViewAllNotifications.BringToFront();
        }

        private void LoadNotificationPopup()
        {
            InitializeNotificationPopup();

            if (notificationPopupList == null)
                return;

            notificationPopupList.SuspendLayout();

            try
            {
                while (notificationPopupList.Controls.Count > 0)
                {
                    Control control =
                        notificationPopupList.Controls[0];

                    notificationPopupList.Controls.Remove(control);

                    control.Dispose();
                }

                if (!UserSession.IsLoggedIn)
                    return;

                using DataTable notifications =
                    DatabaseHelper.ExecuteQuery(

                    @"SELECT TOP 3
                          NotificationID,
                          Title,
                          Message,
                          NotificationType,
                          IsRead,
                          CreatedAt
                      FROM dbo.Notifications
                      WHERE UserID = @UserID
                      ORDER BY CreatedAt DESC,
                               NotificationID DESC",

                    new SqlParameter(
                        "@UserID",
                        UserSession.UserID)
                );

                if (notifications.Rows.Count == 0)
                {
                    Label emptyLabel = new Label
                    {
                        Text = "No notifications yet.",
                        ForeColor = Color.Silver,
                        AutoSize = true,
                        Margin = new Padding(8, 15, 0, 0)
                    };

                    notificationPopupList.Controls.Add(
                        emptyLabel);

                    return;
                }

                foreach (DataRow row in notifications.Rows)
                {
                    AddNotificationPopupCard(row);
                }
            }
            catch (Exception ex)
            {
                Label errorLabel = new Label
                {
                    Text = "Unable to load notifications.",
                    ForeColor = Color.OrangeRed,
                    AutoSize = true
                };

                notificationPopupList.Controls.Add(
                    errorLabel);

                System.Diagnostics.Debug.WriteLine(
                    ex.Message);
            }
            finally
            {
                notificationPopupList.ResumeLayout();
            }
        }

        private void AddNotificationPopupCard(DataRow row)
        {
            if (notificationPopupList == null)
                return;

            bool isRead =
                Convert.ToBoolean(row["IsRead"]);

            string notificationTitle =
                Convert.ToString(row["Title"]) ?? "";

            string message =
                Convert.ToString(row["Message"]) ?? "";

            int cardWidth = Math.Max(
                100,
                notificationPopupList.ClientSize.Width - 24
            );

            Panel card = new Panel
            {
                Width = cardWidth,
                Height = 76,

                BackColor = isRead
                    ? Color.FromArgb(32, 38, 77)
                    : Color.FromArgb(48, 53, 100),

                Margin = new Padding(0, 0, 0, 6)
            };

            Label titleLabel = new Label
            {
                Text = notificationTitle,

                Font = new Font(
                    "Segoe UI", 9, FontStyle.Bold),

                ForeColor = Color.White,

                Location = new Point(8, 6),

                Size = new Size(cardWidth - 30, 20),

                AutoEllipsis = true
            };

            Label messageLabel = new Label
            {
                Text = message,

                Font = new Font("Segoe UI", 8),

                ForeColor = Color.Gainsboro,

                Location = new Point(8, 28),

                Size = new Size(cardWidth - 16, 40),

                AutoEllipsis = true
            };

            card.Controls.Add(titleLabel);
            card.Controls.Add(messageLabel);

            if (!isRead)
            {
                Label unreadDot = new Label
                {
                    Text = "●",

                    ForeColor = Color.MediumPurple,

                    AutoSize = true,

                    Location = new Point(
                        cardWidth - 20, 6)
                };

                card.Controls.Add(unreadDot);
            }

            notificationPopupList.Controls.Add(card);
        }
    }
}