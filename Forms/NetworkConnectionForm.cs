using System;
using System;
using System.Drawing;
using System.Windows.Forms;
using WinFormsApp2.classes;

namespace WinFormsApp2.Forms
{
    public partial class NetworkConnectionForm : Form
    {
        private TextBox txtServerIP;
        private TextBox txtPort;
        private Button btnConnect;
        private Button btnDisconnect;
        private Label lblConnectionStatus;
        private RichTextBox rtbActivityLog;
        private TextBox txtMessage;
        private Button btnSend;
        private Button btnPing;

        public NetworkConnectionForm()
        {
            InitializeCustomUI();
            SubscribeToServiceEvents();
            SyncInitialState();
        }

        private void InitializeCustomUI()
        {
            this.Text = "Network Connection";
            this.Size = new Size(760, 560);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(10, 15, 38);
            this.ForeColor = Color.White;
            this.Font = new Font("Segoe UI", 10F, FontStyle.Regular);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;

            Label lblTitle = new Label
            {
                Text = "Network Connection",
                Font = new Font("Segoe UI", 18F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(25, 18),
                AutoSize = true
            };

            Label lblSubtitle = new Label
            {
                Text = "Smart Home Server Connection",
                Font = new Font("Segoe UI", 10F),
                ForeColor = Color.FromArgb(160, 170, 200),
                Location = new Point(27, 52),
                AutoSize = true
            };

            Panel pnlConnection = new Panel
            {
                BackColor = Color.FromArgb(20, 27, 59),
                Location = new Point(25, 85),
                Size = new Size(695, 115)
            };

            Label lblIpTitle = new Label
            {
                Text = "Server IP Address",
                ForeColor = Color.FromArgb(190, 200, 230),
                Location = new Point(18, 15),
                AutoSize = true
            };

            txtServerIP = new TextBox
            {
                Name = "txtServerIP",
                Text = "127.0.0.1",
                BackColor = Color.FromArgb(10, 15, 38),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10.5F),
                Location = new Point(18, 40),
                Size = new Size(180, 28)
            };

            Label lblPortTitle = new Label
            {
                Text = "Port Number",
                ForeColor = Color.FromArgb(190, 200, 230),
                Location = new Point(215, 15),
                AutoSize = true
            };

            txtPort = new TextBox
            {
                Name = "txtPort",
                Text = "5000",
                BackColor = Color.FromArgb(10, 15, 38),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10.5F),
                Location = new Point(215, 40),
                Size = new Size(90, 28)
            };

            btnConnect = new Button
            {
                Name = "btnConnect",
                Text = "Connect",
                BackColor = Color.FromArgb(123, 72, 246),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Location = new Point(325, 38),
                Size = new Size(105, 32),
                Cursor = Cursors.Hand
            };
            btnConnect.FlatAppearance.BorderSize = 0;
            btnConnect.Click += BtnConnect_Click;

            btnDisconnect = new Button
            {
                Name = "btnDisconnect",
                Text = "Disconnect",
                BackColor = Color.FromArgb(163, 45, 73),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Location = new Point(440, 38),
                Size = new Size(110, 32),
                Enabled = false,
                Cursor = Cursors.Hand
            };
            btnDisconnect.FlatAppearance.BorderSize = 0;
            btnDisconnect.Click += BtnDisconnect_Click;

            btnPing = new Button
            {
                Name = "btnPing",
                Text = "Ping",
                BackColor = Color.FromArgb(45, 55, 95),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Location = new Point(560, 38),
                Size = new Size(80, 32),
                Enabled = false,
                Cursor = Cursors.Hand
            };
            btnPing.FlatAppearance.BorderSize = 0;
            btnPing.Click += BtnPing_Click;

            lblConnectionStatus = new Label
            {
                Name = "lblConnectionStatus",
                Text = "● Disconnected",
                ForeColor = Color.FromArgb(235, 87, 87),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Location = new Point(18, 80),
                AutoSize = true
            };

            pnlConnection.Controls.AddRange(new Control[]
            {
                lblIpTitle, txtServerIP, lblPortTitle, txtPort,
                btnConnect, btnDisconnect, btnPing, lblConnectionStatus
            });

            Panel pnlLog = new Panel
            {
                BackColor = Color.FromArgb(20, 27, 59),
                Location = new Point(25, 215),
                Size = new Size(695, 290)
            };

            Label lblLogTitle = new Label
            {
                Text = "Communication Log",
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(18, 12),
                AutoSize = true
            };

            rtbActivityLog = new RichTextBox
            {
                Name = "rtbActivityLog",
                Text = "",
                BackColor = Color.FromArgb(10, 15, 38),
                ForeColor = Color.FromArgb(220, 225, 245),
                BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 9.5F),
                Location = new Point(18, 42),
                Size = new Size(658, 185),
                ReadOnly = true
            };

            txtMessage = new TextBox
            {
                Name = "txtMessage",
                Text = "",
                PlaceholderText = "Enter message to send...",
                BackColor = Color.FromArgb(10, 15, 38),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10.5F),
                Location = new Point(18, 240),
                Size = new Size(540, 30)
            };
            txtMessage.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    BtnSend_Click(this, EventArgs.Empty);
                }
            };

            btnSend = new Button
            {
                Name = "btnSend",
                Text = "Send",
                BackColor = Color.FromArgb(123, 72, 246),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Location = new Point(568, 239),
                Size = new Size(108, 32),
                Enabled = false,
                Cursor = Cursors.Hand
            };
            btnSend.FlatAppearance.BorderSize = 0;
            btnSend.Click += BtnSend_Click;

            pnlLog.Controls.AddRange(new Control[]
            {
                lblLogTitle, rtbActivityLog, txtMessage, btnSend
            });

            this.Controls.AddRange(new Control[] { lblTitle, lblSubtitle, pnlConnection, pnlLog });
        }

        private void SubscribeToServiceEvents()
        {
            TcpClientService.Instance.ConnectionStatusChanged += OnConnectionStatusChanged;
            TcpClientService.Instance.LogAdded += OnLogAdded;
        }

        private void SyncInitialState()
        {
            bool connected = TcpClientService.Instance.IsConnected;
            txtServerIP.Text = TcpClientService.Instance.CurrentServerIP;
            txtPort.Text = TcpClientService.Instance.CurrentPort.ToString();
            UpdateConnectionUI(connected, connected ? "Connected" : "Disconnected");

            if (!connected)
                AppendLog("Waiting for connection...");
        }

        private async void BtnConnect_Click(object? sender, EventArgs e)
        {
            string ip = txtServerIP.Text.Trim();
            if (string.IsNullOrWhiteSpace(ip))
            {
                MessageBox.Show("Please enter the Server IP Address.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!int.TryParse(txtPort.Text.Trim(), out int port) || port < 1 || port > 65535)
            {
                MessageBox.Show("Please enter a valid Port Number (1 - 65535).", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            btnConnect.Enabled = false;
            try
            {
                await TcpClientService.Instance.ConnectAsync(ip, port);
            }
            catch (Exception ex)
            {
                btnConnect.Enabled = true;
                MessageBox.Show($"Could not connect to server:\n{ex.Message}", "Connection Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async void BtnDisconnect_Click(object? sender, EventArgs e)
        {
            await TcpClientService.Instance.DisconnectAsync();
        }

        private async void BtnPing_Click(object? sender, EventArgs e)
        {
            if (!TcpClientService.Instance.IsConnected) return;
            try
            {
                await TcpClientService.Instance.SendAsync(new NetworkMessage { Type = "PING" });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ping failed:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async void BtnSend_Click(object? sender, EventArgs e)
        {
            string rawText = txtMessage.Text.Trim();
            if (string.IsNullOrWhiteSpace(rawText))
            {
                MessageBox.Show("Please enter a message before sending.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!TcpClientService.Instance.IsConnected)
            {
                MessageBox.Show("You are not connected to the server.", "Not Connected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                var msg = new NetworkMessage
                {
                    Type = "MESSAGE",
                    RequestId = Guid.NewGuid().ToString("N")[..6],
                    Message = rawText,
                    Content = rawText
                };

                await TcpClientService.Instance.SendAsync(msg);
                txtMessage.Clear();
                txtMessage.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to send message:\n{ex.Message}", "Send Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnConnectionStatusChanged(bool isConnected, string statusText)
        {
            if (this.IsDisposed) return;

            if (this.InvokeRequired)
                this.BeginInvoke(new Action(() => UpdateConnectionUI(isConnected, statusText)));
            else
                UpdateConnectionUI(isConnected, statusText);
        }

        private void UpdateConnectionUI(bool isConnected, string statusText)
        {
            lblConnectionStatus.Text = $"● {statusText}";
            lblConnectionStatus.ForeColor = isConnected
                ? Color.FromArgb(49, 227, 128)
                : Color.FromArgb(235, 87, 87);

            btnConnect.Enabled = !isConnected;
            txtServerIP.Enabled = !isConnected;
            txtPort.Enabled = !isConnected;

            btnDisconnect.Enabled = isConnected;
            btnSend.Enabled = isConnected;
            btnPing.Enabled = isConnected;
        }

        private void OnLogAdded(string message)
        {
            if (this.IsDisposed) return;

            if (this.InvokeRequired)
                this.BeginInvoke(new Action(() => AppendLog(message)));
            else
                AppendLog(message);
        }

        private void AppendLog(string message)
        {
            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            rtbActivityLog.AppendText($"[{timestamp}] {message}{Environment.NewLine}");
            rtbActivityLog.ScrollToCaret();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            TcpClientService.Instance.ConnectionStatusChanged -= OnConnectionStatusChanged;
            TcpClientService.Instance.LogAdded -= OnLogAdded;
            base.OnFormClosing(e);
        }
    }
}
