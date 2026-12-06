
using System;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using WinFormsApp2.classes;
using WinFormsApp2.Popups;

namespace WinFormsApp2
{
    public partial class auth
    {
        private bool resizingTriggers;

        // ==========================================
        // INITIALIZE TRIGGERS UI
        // ==========================================

        private void InitializeTriggersUI(bool loadImmediately = true)
        {
            pnlTriggers.AutoScrollPosition = Point.Empty;

            pnlTriggers.AutoScroll = true;
            pnlTriggers.AutoSize = false;

            pnlTriggers.HorizontalScroll.Enabled = false;

            flpSavedTriggers.AutoScroll = false;

            flpSavedTriggers.AutoSize = false;

            flpSavedTriggers.FlowDirection =
                FlowDirection.TopDown;

            flpSavedTriggers.WrapContents = false;

            flpSavedTriggers.Dock = DockStyle.None;

            flpSavedTriggers.Anchor =
                AnchorStyles.Top | AnchorStyles.Left;

            flpSavedTriggers.BackColor =
                pnlTriggers.BackColor;

            flpSavedTriggers.Margin = Padding.Empty;

            flpSavedTriggers.Padding = Padding.Empty;

            flpSavedTriggers.MinimumSize = Size.Empty;

            flpSavedTriggers.MaximumSize = Size.Empty;

            lblSavedTriggers.ForeColor = Color.White;

            lblSavedTriggers.BackColor =
                Color.Transparent;

            lblSavedTriggers.AutoSize = true;

            // Ensure both controls belong to pnlTriggers.

            if (lblSavedTriggers.Parent != pnlTriggers)
            {
                pnlTriggers.Controls.Add(lblSavedTriggers);
            }

            if (flpSavedTriggers.Parent != pnlTriggers)
            {
                pnlTriggers.Controls.Add(flpSavedTriggers);
            }

            // Find the bottom of the original trigger buttons.

            int bottom = pnlTriggers.Controls
                .Cast<Control>()
                .Where(c =>
                    c != lblSavedTriggers &&
                    c != flpSavedTriggers)
                .Select(c => c.Bottom)
                .DefaultIfEmpty(0)
                .Max();

            lblSavedTriggers.Location =
                new Point(12, bottom + 12);

            flpSavedTriggers.Location =
                new Point(
                    12,
                    lblSavedTriggers.Bottom + 10
                );

            pnlTriggers.SizeChanged += (_, _) =>
            {
                ResizeTriggerCards();
            };

            ResizeTriggerCards();

            if (loadImmediately)
            {
                LoadTriggers();
            }
        }


        // ==========================================
        // LOAD SAVED TRIGGERS (ASYNC)
        // ==========================================

        private void LoadTriggers()
        {
            _ = LoadTriggersAsync();
        }

        private async System.Threading.Tasks.Task LoadTriggersAsync(
            System.Threading.CancellationToken cancellationToken = default)
        {
            if (!UserSession.IsLoggedIn || IsDisposed || Disposing)
                return;

            try
            {
                int userId = UserSession.UserID;

                using DataTable dt =
                    await DatabaseHelper.ExecuteQueryAsync(
                        @"SELECT
                            TriggerID,
                            TriggerType,
                            ConditionOperator,
                            ThresholdValue,
                            ConditionValue,
                            IsEnabled

                          FROM dbo.AutomationTriggers

                          WHERE UserID = @UserID

                          ORDER BY TriggerID",
                        cancellationToken,
                        new SqlParameter("@UserID", SqlDbType.Int) { Value = userId }
                    );

                if (IsDisposed || Disposing || userId != UserSession.UserID)
                    return;

                flpSavedTriggers.SuspendLayout();

                try
                {
                    ClearContainer(flpSavedTriggers);

                    lblSavedTriggers.Text =
                        $"Saved Triggers ({dt.Rows.Count})";

                    foreach (DataRow row in dt.Rows)
                    {
                        Panel card =
                            CreateTriggerCard(row);

                        flpSavedTriggers.Controls.Add(card);
                    }

                    if (dt.Rows.Count == 0)
                    {
                        Label lblEmpty = new Label
                        {
                            Text = "No saved triggers yet.",

                            ForeColor = Color.LightGray,

                            Font = new Font(
                                "Segoe UI", 10
                            ),

                            AutoSize = false,

                            Height = 35,

                            TextAlign =
                                ContentAlignment.MiddleLeft,

                            Margin = Padding.Empty
                        };

                        flpSavedTriggers.Controls.Add(
                            lblEmpty
                        );
                    }
                }
                finally
                {
                    flpSavedTriggers.ResumeLayout();

                    ResizeTriggerCards();
                }
            }
            catch (OperationCanceledException)
            {
                // Cancelled cleanly during reload or navigation.
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                {
                    ShowDatabaseError(
                        "Unable to load triggers: " +
                        ex.Message
                    );
                }
            }
        }


        // ==========================================
        // CREATE TRIGGER CARD
        // ==========================================

        private Panel CreateTriggerCard(DataRow row)
        {
            int triggerID =
                Convert.ToInt32(row["TriggerID"]);

            string triggerType =
                row["TriggerType"].ToString() ?? "";

            string conditionOperator =
                row["ConditionOperator"].ToString() ?? "";

            string conditionValue =
                row["ConditionValue"].ToString() ?? "";

            bool isEnabled =
                Convert.ToBoolean(row["IsEnabled"]);

            string conditionText =
                conditionOperator;

            if (row["ThresholdValue"] != DBNull.Value)
            {
                decimal threshold =
                    Convert.ToDecimal(
                        row["ThresholdValue"]
                    );

                conditionText +=
                    " " + threshold.ToString("0.##");

                switch (triggerType.ToLowerInvariant())
                {
                    case "temperature":
                        conditionText += " °C";
                        break;

                    case "humidity":
                        conditionText += " %";
                        break;

                    case "light level":
                        conditionText += " lux";
                        break;
                }
            }

            if (!string.IsNullOrWhiteSpace(conditionValue))
            {
                conditionText += " " + conditionValue;
            }

            conditionText = conditionText.Trim();

            if (string.IsNullOrWhiteSpace(conditionText))
            {
                conditionText = "No condition specified";
            }

            Panel card = new Panel
            {
                Width = GetTriggerCardWidth(),

                Height = 108,

                BackColor =
                    Color.FromArgb(32, 39, 78),

                Margin = new Padding(0, 0, 0, 10),

                Tag = triggerID
            };


            // Trigger Name

            Label lblName = new Label
            {
                Text = triggerType,

                ForeColor = Color.White,

                Font = new Font(
                    "Segoe UI",
                    11,
                    FontStyle.Bold
                ),

                Location = new Point(10, 7),

                Height = 25,

                AutoEllipsis = true
            };


            // Trigger Condition

            Label lblCondition = new Label
            {
                Text = conditionText,

                ForeColor =
                    Color.FromArgb(169, 177, 207),

                Font = new Font("Segoe UI", 9),

                Location = new Point(10, 34),

                Height = 24,

                AutoEllipsis = true
            };


            // ON / OFF Button

            Button btnToggle =
                CreateTriggerButton(
                    isEnabled ? "ON" : "OFF",

                    isEnabled
                        ? Color.FromArgb(112, 72, 220)
                        : Color.FromArgb(80, 85, 110)
                );

            btnToggle.Click += (_, _) =>
            {
                ToggleTrigger(triggerID, isEnabled);
            };


            // EDIT Button

            Button btnEdit =
                CreateTriggerButton(
                    "Edit",
                    Color.FromArgb(112, 72, 220)
                );

            btnEdit.Click += (_, _) =>
            {
                EditTrigger(triggerType);
            };


            // DELETE Button

            Button btnDelete =
                CreateTriggerButton(
                    "Delete",
                    Color.FromArgb(160, 40, 65)
                );

            btnDelete.Click += (_, _) =>
            {
                DeleteTrigger(triggerID);
            };


            // Responsive Card Layout

            void ArrangeCard()
            {
                int availableWidth =
                    Math.Max(1, card.Width - 20);

                lblName.Width = availableWidth;

                lblCondition.Width = availableWidth;

                int buttonWidth =
                    Math.Max(
                        1,
                        (availableWidth - 12) / 3
                    );

                btnToggle.Size =
                    new Size(buttonWidth, 30);

                btnEdit.Size =
                    new Size(buttonWidth, 30);

                btnDelete.Size =
                    new Size(buttonWidth, 30);

                btnToggle.Location =
                    new Point(10, 68);

                btnEdit.Location =
                    new Point(
                        btnToggle.Right + 6,
                        68
                    );

                btnDelete.Location =
                    new Point(
                        btnEdit.Right + 6,
                        68
                    );
            }

            card.Controls.Add(lblName);
            card.Controls.Add(lblCondition);
            card.Controls.Add(btnToggle);
            card.Controls.Add(btnEdit);
            card.Controls.Add(btnDelete);

            ArrangeCard();

            card.SizeChanged += (_, _) =>
            {
                ArrangeCard();
            };

            return card;
        }


        // ==========================================
        // CREATE BUTTON
        // ==========================================

        private Button CreateTriggerButton(
            string text,
            Color backColor)
        {
            Button button = new Button
            {
                Text = text,

                BackColor = backColor,

                ForeColor = Color.White,

                FlatStyle = FlatStyle.Flat,

                Font = new Font(
                    "Segoe UI",
                    9,
                    FontStyle.Bold
                ),

                Cursor = Cursors.Hand,

                UseVisualStyleBackColor = false
            };

            button.FlatAppearance.BorderSize = 0;

            return button;
        }


        // ==========================================
        // CALCULATE CARD WIDTH
        // ==========================================

        private int GetTriggerCardWidth()
        {
            return Math.Max(
                1,
                pnlTriggers.Width -
                SystemInformation.VerticalScrollBarWidth -
                30
            );
        }


        // ==========================================
        // RESIZE SAVED TRIGGERS
        // ==========================================

        private void ResizeTriggerCards()
        {
            if (resizingTriggers)
                return;

            resizingTriggers = true;

            try
            {
                int width = GetTriggerCardWidth();

                flpSavedTriggers.SuspendLayout();

                try
                {
                    flpSavedTriggers.Width = width;

                    int totalHeight = 0;

                    foreach (Control control in
                        flpSavedTriggers.Controls)
                    {
                        control.Width = width;

                        totalHeight +=
                            control.Height +
                            control.Margin.Vertical;
                    }

                    flpSavedTriggers.Height =
                        Math.Max(40, totalHeight + 5);
                }
                finally
                {
                    flpSavedTriggers.ResumeLayout();
                }

                int scrollOffset =
                    -pnlTriggers.AutoScrollPosition.Y;

                int contentHeight =
                    flpSavedTriggers.Bottom +
                    scrollOffset + 15;

                pnlTriggers.AutoScrollMinSize =
                    new Size(0, contentHeight);

                pnlTriggers.HorizontalScroll.Enabled =
                    false;

                pnlTriggers.HorizontalScroll.Visible =
                    false;
            }
            finally
            {
                resizingTriggers = false;
            }
        }


        // ==========================================
        // ENABLE / DISABLE TRIGGER
        // ==========================================

        private void ToggleTrigger(
            int triggerID,
            bool currentStatus)
        {
            if (!UserSession.IsLoggedIn)
                return;

            try
            {
                int rows =
                    DatabaseHelper.ExecuteNonQuery(
                        @"UPDATE dbo.AutomationTriggers

                          SET IsEnabled = @IsEnabled

                          WHERE TriggerID = @TriggerID

                          AND UserID = @UserID",

                        new SqlParameter(
                            "@IsEnabled",
                            SqlDbType.Bit
                        )
                        {
                            Value = !currentStatus
                        },

                        new SqlParameter(
                            "@TriggerID",
                            SqlDbType.Int
                        )
                        {
                            Value = triggerID
                        },

                        new SqlParameter(
                            "@UserID",
                            SqlDbType.Int
                        )
                        {
                            Value = UserSession.UserID
                        }
                    );

                if (rows == 0)
                {
                    MessageBox.Show(
                        "Trigger not found."
                    );
                }

                LoadTriggers();
            }
            catch (Exception ex)
            {
                ShowDatabaseError(
                    "Unable to update trigger: " +
                    ex.Message
                );
            }
        }


        // ==========================================
        // EDIT TRIGGER
        // ==========================================

        private void EditTrigger(string triggerType)
        {
            if (!UserSession.IsLoggedIn)
                return;

            using TriggerDetailsForm form =
                new TriggerDetailsForm();

            form.SetTriggerType(triggerType);

            if (form.ShowDialog(this) ==
                DialogResult.OK)
            {
                LoadTriggers();
            }
        }


        // ==========================================
        // DELETE TRIGGER
        // ==========================================

        private void DeleteTrigger(int triggerID)
        {
            if (!UserSession.IsLoggedIn)
                return;

            DialogResult result =
                MessageBox.Show(
                    "Are you sure you want to delete " +
                    "this trigger?",

                    "Delete Trigger",

                    MessageBoxButtons.YesNo,

                    MessageBoxIcon.Warning,

                    MessageBoxDefaultButton.Button2
                );

            if (result != DialogResult.Yes)
                return;

            try
            {
                int rows =
                    DatabaseHelper.ExecuteNonQuery(
                        @"DELETE FROM dbo.AutomationTriggers

                          WHERE TriggerID = @TriggerID

                          AND UserID = @UserID",

                        new SqlParameter(
                            "@TriggerID",
                            SqlDbType.Int
                        )
                        {
                            Value = triggerID
                        },

                        new SqlParameter(
                            "@UserID",
                            SqlDbType.Int
                        )
                        {
                            Value = UserSession.UserID
                        }
                    );

                if (rows == 0)
                {
                    MessageBox.Show(
                        "Trigger not found."
                    );
                }

                LoadTriggers();
            }
            catch (Exception ex)
            {
                ShowDatabaseError(
                    "Unable to delete trigger: " +
                    ex.Message
                );
            }
        }
    }
}
