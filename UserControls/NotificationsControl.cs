
using System;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using WinFormsApp2.classes;

namespace WinFormsApp2.UserControls
{
    public partial class NotificationsControl : UserControl
    {
        private bool showUnreadOnly = false;

        private readonly Color unreadColor =
            Color.FromArgb(41, 46, 92);

        private readonly Color readColor =
            Color.FromArgb(32, 38, 77);

        private readonly Color purpleColor =
            Color.FromArgb(112, 72, 220);

        public NotificationsControl()
        {
            InitializeComponent();

            DoubleBuffered = true;

            InitializeNotificationsUI();

            RefreshNotifications();
        }

        // ==============================
        // Initialize UI
        // ==============================

        private void InitializeNotificationsUI()
        {
            pnlNotification1.Visible = false;
            pnlNotification2.Visible = false;
            pnlNotification3.Visible = false;
            pnlNotification4.Visible = false;

            flpNotifications.Visible = true;
            flpNotifications.AutoScroll = true;
            flpNotifications.WrapContents = false;

            flpNotifications.FlowDirection =
                FlowDirection.TopDown;

            flpNotifications.BringToFront();

            flpNotifications.Resize += (s, e) =>
            {
                ResizeNotificationCards();
            };
        }

        // ==============================
        // Load Notifications
        // ==============================

        private void RefreshNotifications()
        {
            flpNotifications.SuspendLayout();

            try
            {
                ClearNotificationCards();

                if (!UserSession.IsLoggedIn)
                    return;

                string query = @"
                    SELECT
                        NotificationID,
                        Title,
                        Message,
                        NotificationType,
                        IsRead,
                        CreatedAt
                    FROM dbo.Notifications
                    WHERE UserID = @UserID
                    ORDER BY
                        CreatedAt DESC,
                        NotificationID DESC";

                using DataTable dt =
                    DatabaseHelper.ExecuteQuery(
                        query,
                        new SqlParameter(
                            "@UserID",
                            UserSession.UserID
                        )
                    );

                int unreadCount = 0;
                int displayedCount = 0;

                foreach (DataRow row in dt.Rows)
                {
                    bool isRead =
                        Convert.ToBoolean(row["IsRead"]);

                    if (!isRead)
                        unreadCount++;

                    if (showUnreadOnly && isRead)
                        continue;

                    Panel card =
                        CreateNotificationCard(row);

                    flpNotifications.Controls.Add(card);

                    displayedCount++;
                }

                btnUnread.Text =
                    $"Unread ({unreadCount})";

                btnMarkAllRead.Enabled =
                    unreadCount > 0;

                btnAll.BackColor = showUnreadOnly
                    ? Color.FromArgb(48, 54, 93)
                    : purpleColor;

                btnUnread.BackColor = showUnreadOnly
                    ? purpleColor
                    : Color.FromArgb(48, 54, 93);

                if (displayedCount == 0)
                {
                    ShowEmptyMessage();
                }

                ResizeNotificationCards();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to load notifications.\n"
                    + ex.Message,
                    "Notifications Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
            finally
            {
                flpNotifications.ResumeLayout();
            }
        }

        // ==============================
        // Create Dynamic Card
        // ==============================

        private Panel CreateNotificationCard(
            DataRow row)
        {
            int notificationID =
                Convert.ToInt32(
                    row["NotificationID"]
                );

            string title =
                Convert.ToString(row["Title"]) ?? "";

            string message =
                Convert.ToString(row["Message"]) ?? "";

            string type =
                Convert.ToString(
                    row["NotificationType"]
                ) ?? "";

            bool isRead =
                Convert.ToBoolean(row["IsRead"]);

            DateTime createdAt =
                Convert.ToDateTime(row["CreatedAt"]);

            Panel card = new Panel
            {
                Width = GetCardWidth(),
                Height = 110,

                BackColor = isRead
                    ? readColor
                    : unreadColor,

                Margin = new Padding(5, 5, 5, 12),

                Cursor = Cursors.Hand
            };

            // Notification indicator

            Panel indicator = new Panel
            {
                Size = new Size(5, 76),

                Location = new Point(10, 17),

                BackColor =
                    GetNotificationColor(type)
            };

            card.Controls.Add(indicator);

            // Title

            Label lblTitle = new Label
            {
                Text = title,

                Font = new Font(
                    "Segoe UI",
                    12,
                    FontStyle.Bold
                ),

                ForeColor = Color.White,

                Location = new Point(28, 12),

                Size = new Size(
                    Math.Max(1, card.Width - 55),
                    26
                ),

                AutoEllipsis = true,

                Anchor = AnchorStyles.Top |
                         AnchorStyles.Left |
                         AnchorStyles.Right,

                Cursor = Cursors.Hand
            };

            // Message

            Label lblMessage = new Label
            {
                Text = message,

                Font = new Font(
                    "Segoe UI",
                    10
                ),

                ForeColor = Color.Gainsboro,

                Location = new Point(28, 40),

                Size = new Size(
                    Math.Max(1, card.Width - 55),
                    38
                ),

                AutoEllipsis = true,

                Anchor = AnchorStyles.Top |
                         AnchorStyles.Left |
                         AnchorStyles.Right,

                Cursor = Cursors.Hand
            };

            // Time and Type

            Label lblTime = new Label
            {
                Text =
                    $"{type}  •  " +
                    createdAt.ToString(
                        "dd MMM yyyy, hh:mm tt"
                    ),

                Font = new Font(
                    "Segoe UI",
                    9
                ),

                ForeColor = Color.Silver,

                Location = new Point(28, 82),

                Size = new Size(
                    Math.Max(1, card.Width - 55),
                    22
                ),

                AutoEllipsis = true,

                Anchor = AnchorStyles.Top |
                         AnchorStyles.Left |
                         AnchorStyles.Right,

                Cursor = Cursors.Hand
            };

            card.Controls.Add(lblTitle);
            card.Controls.Add(lblMessage);
            card.Controls.Add(lblTime);

            // Unread indicator

            if (!isRead)
            {
                Label unreadDot = new Label
                {
                    Text = "●",

                    Font = new Font(
                        "Segoe UI",
                        12
                    ),

                    ForeColor = Color.MediumPurple,

                    Size = new Size(22, 25),

                    Location = new Point(
                        card.Width - 28,
                        10
                    ),

                    Anchor = AnchorStyles.Top |
                             AnchorStyles.Right,

                    Cursor = Cursors.Hand
                };

                card.Controls.Add(unreadDot);
            }

            // GDI+ Rounded Corners

            ApplyRoundedNotificationCard(card);

            card.Resize += (s, e) =>
            {
                ApplyRoundedNotificationCard(card);
            };

            // Click to mark as read

            EventHandler markRead = (s, e) =>
            {
                if (!isRead)
                {
                    MarkNotificationAsRead(
                        notificationID
                    );
                }
            };

            card.Click += markRead;

            foreach (Control control in card.Controls)
            {
                control.Click += markRead;
            }

            return card;
        }

        // ==============================
        // GDI+ Rounded Corners
        // ==============================

        private void ApplyRoundedNotificationCard(
            Panel panel)
        {
            if (panel.Width < 2 ||
                panel.Height < 2)
                return;

            int diameter = Math.Min(
                24,
                Math.Min(
                    panel.Width,
                    panel.Height
                )
            );

            using GraphicsPath path =
                new GraphicsPath();

            path.AddArc(
                0, 0,
                diameter, diameter,
                180, 90
            );

            path.AddArc(
                panel.Width - diameter,
                0,
                diameter, diameter,
                270, 90
            );

            path.AddArc(
                panel.Width - diameter,
                panel.Height - diameter,
                diameter, diameter,
                0, 90
            );

            path.AddArc(
                0,
                panel.Height - diameter,
                diameter, diameter,
                90, 90
            );

            path.CloseFigure();

            Region? oldRegion = panel.Region;

            panel.Region = new Region(path);

            oldRegion?.Dispose();
        }

        // ==============================
        // Notification Type Colors
        // ==============================

        private Color GetNotificationColor(
            string type)
        {
            switch (type.Trim().ToLowerInvariant())
            {
                case "security":
                    return Color.OrangeRed;

                case "device":
                    return Color.MediumPurple;

                case "energy":
                    return Color.Gold;

                case "automation":
                    return Color.LimeGreen;

                case "system":
                    return Color.DeepSkyBlue;

                default:
                    return Color.Silver;
            }
        }

        // ==============================
        // Mark One Notification as Read
        // ==============================

        private void MarkNotificationAsRead(
            int notificationID)
        {
            if (!UserSession.IsLoggedIn)
                return;

            try
            {
                string query = @"
                    UPDATE dbo.Notifications
                    SET IsRead = 1
                    WHERE NotificationID =
                        @NotificationID
                    AND UserID = @UserID
                    AND IsRead = 0";

                DatabaseHelper.ExecuteNonQuery(
                    query,

                    new SqlParameter(
                        "@NotificationID",
                        notificationID
                    ),

                    new SqlParameter(
                        "@UserID",
                        UserSession.UserID
                    )
                );

                RefreshNotifications();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Notification Error"
                );
            }
        }

        // ==============================
        // Mark All as Read
        // ==============================

        private void btnMarkAllRead_Click(
            object sender,
            EventArgs e)
        {
            if (!UserSession.IsLoggedIn)
                return;

            try
            {
                string query = @"
                    UPDATE dbo.Notifications
                    SET IsRead = 1
                    WHERE UserID = @UserID
                    AND IsRead = 0";

                DatabaseHelper.ExecuteNonQuery(
                    query,

                    new SqlParameter(
                        "@UserID",
                        UserSession.UserID
                    )
                );

                showUnreadOnly = false;

                RefreshNotifications();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Notification Error"
                );
            }
        }

        // ==============================
        // Filters
        // ==============================

        private void btnAll_Click(
            object sender,
            EventArgs e)
        {
            showUnreadOnly = false;

            RefreshNotifications();
        }

        private void btnUnread_Click(
            object sender,
            EventArgs e)
        {
            showUnreadOnly = true;

            RefreshNotifications();
        }

        // ==============================
        // Empty State
        // ==============================

        private void ShowEmptyMessage()
        {
            Label lblEmpty = new Label
            {
                Text = showUnreadOnly
                    ? "No unread notifications."
                    : "No notifications yet.",

                ForeColor = Color.Silver,

                Font = new Font(
                    "Segoe UI",
                    12
                ),

                AutoSize = false,

                Width = GetCardWidth(),

                Height = 80,

                TextAlign =
                    ContentAlignment.MiddleCenter
            };

            flpNotifications.Controls.Add(
                lblEmpty
            );
        }

        // ==============================
        // Resize Cards
        // ==============================

        private int GetCardWidth()
        {
            return Math.Max(
                100,
                flpNotifications.ClientSize.Width
                - SystemInformation.VerticalScrollBarWidth
                - 20
            );
        }

        private void ResizeNotificationCards()
        {
            foreach (
                Control control
                in flpNotifications.Controls)
            {
                control.Width = GetCardWidth();
            }
        }

        // ==============================
        // Clear Old Dynamic Cards
        // ==============================

        private void ClearNotificationCards()
        {
            while (
                flpNotifications.Controls.Count > 0)
            {
                Control control =
                    flpNotifications.Controls[0];

                flpNotifications.Controls.Remove(
                    control
                );

                control.Dispose();
            }
        }
    }
}
