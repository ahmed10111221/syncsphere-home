using System;
using System.Data;
using System.Net.Mail;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using WinFormsApp2.classes;

namespace WinFormsApp2.Forms
{
    public partial class RegesterForm : Form
    {
        public RegesterForm()
        {
            InitializeComponent();
            WinFormsApp2.Controls.RoundedUIHelper.ApplyToForm(this);
            Load += (_, _) =>
            {
                int height = WinFormsApp2.Controls.RoundedUIHelper.ScalePixels(this, 38);
                foreach (TextBox input in new[] { txtFullName, txtEmail, txtPassword, txtConfirmPassword })
                    WinFormsApp2.Controls.RoundedInputFrame.Wrap(input, height);
            };

            btnRegister.Click += btnRegister_Click;
            btnGoLogin.Click += btnGoLogin_Click;
        }

        private void btnRegister_Click(object sender, EventArgs e)
        {
            string fullName = txtFullName.Text.Trim();
            string email = txtEmail.Text.Trim();
            string password = txtPassword.Text;
            string confirmPassword = txtConfirmPassword.Text;

            // Validate required fields
            if (string.IsNullOrWhiteSpace(fullName) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show("Please complete all fields.");
                return;
            }

            // Validate field lengths
            if (fullName.Length > 100 || email.Length > 150)
            {
                MessageBox.Show("Name or email is too long.");
                return;
            }

            // Validate email
            if (!MailAddress.TryCreate(email, out var address) ||
                address.Address != email)
            {
                MessageBox.Show("Please enter a valid email.");
                return;
            }

            // Validate password
            if (password.Length < 8)
            {
                MessageBox.Show(
                    "Password must contain at least 8 characters.");
                return;
            }

            if (password != confirmPassword)
            {
                MessageBox.Show("Passwords do not match.");
                return;
            }

            if (!chkTerms.Checked)
            {
                MessageBox.Show("Please accept the Terms.");
                return;
            }

            try
            {
                string passwordHash =
                    PasswordHelper.HashPassword(password);

                using SqlConnection connection =
                    DatabaseConnection.GetConnection();

                connection.Open();

                using SqlTransaction transaction =
                    connection.BeginTransaction(
                        IsolationLevel.Serializable);

                // Check if email already exists
                string checkQuery = @"
                    SELECT COUNT(*)
                    FROM dbo.Users
                    WHERE Email = @Email";

                using SqlCommand checkCommand =
                    new SqlCommand(
                        checkQuery, connection, transaction);

                checkCommand.Parameters.Add(
                    "@Email", SqlDbType.NVarChar, 150).Value = email;

                int count = Convert.ToInt32(
                    checkCommand.ExecuteScalar());

                if (count > 0)
                {
                    transaction.Rollback();
                    MessageBox.Show("Email already registered.");
                    return;
                }

                // Insert new user
                string insertUserQuery = @"
                    INSERT INTO dbo.Users
                    (
                        FullName,
                        Email,
                        PasswordHash,
                        CreatedAt,
                        AccountType,
                        TermsAcceptedAt
                    )
                    OUTPUT INSERTED.UserID
                    VALUES
                    (
                        @FullName,
                        @Email,
                        @PasswordHash,
                        SYSDATETIME(),
                        'Home Owner',
                        SYSDATETIME()
                    )";

                using SqlCommand userCommand =
                    new SqlCommand(
                        insertUserQuery, connection, transaction);

                userCommand.Parameters.Add(
                    "@FullName", SqlDbType.NVarChar, 100).Value =
                    fullName;

                userCommand.Parameters.Add(
                    "@Email", SqlDbType.NVarChar, 150).Value =
                    email;

                userCommand.Parameters.Add(
                    "@PasswordHash", SqlDbType.NVarChar, 255).Value =
                    passwordHash;

                int userID = Convert.ToInt32(
                    userCommand.ExecuteScalar());

                // Create default user settings
                string settingsQuery = @"
                    INSERT INTO dbo.UserSettings
                    (
                        UserID,
                        TwoFactorEnabled,
                        SecurityAlerts,
                        DeviceNotifications,
                        AutomationUpdates,
                        Theme,
                        Language,
                        UpdatedAt
                    )
                    VALUES
                    (
                        @UserID,
                        0,
                        1,
                        1,
                        1,
                        'Dark',
                        'English',
                        SYSDATETIME()
                    )";

                using SqlCommand settingsCommand =
                    new SqlCommand(
                        settingsQuery, connection, transaction);

                settingsCommand.Parameters.Add(
                    "@UserID", SqlDbType.Int).Value = userID;

                settingsCommand.ExecuteNonQuery();

                transaction.Commit();

                MessageBox.Show(
                    "Account created successfully!",
                    "Success",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                this.Close();
            }
            catch (SqlException ex)
                when (ex.Number == 2601 || ex.Number == 2627)
            {
                MessageBox.Show("Account already exists.");
            }
            catch (Exception)
            {
                MessageBox.Show(
                    "Registration failed. Please try again.");
            }
        }

        private void btnGoLogin_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}
