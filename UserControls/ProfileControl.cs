using System;
using System.Data;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using WinFormsApp2.classes;
using WinFormsApp2.Popups;

namespace WinFormsApp2.UserControls
{
    public partial class ProfileControl : UserControl
    {
        public ProfileControl()
        {
            InitializeComponent();

            Load += ProfileControl_Load;
        }

        private void ProfileControl_Load(object sender, EventArgs e)
        {
            LoadUserProfile();
            LoadProfileStatistics();
        }

        private void LoadUserProfile()
        {
            if (!UserSession.IsLoggedIn)
                return;

            try
            {
                DataTable dt = DatabaseHelper.ExecuteQuery(
                    @"SELECT FullName,
                             Email,
                             PhoneNumber,
                             AccountType
                      FROM dbo.Users
                      WHERE UserID = @UserID",

                    new SqlParameter(
                        "@UserID", UserSession.UserID)
                );

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show("User not found.");
                    return;
                }

                DataRow user = dt.Rows[0];

                string fullName =
                    user["FullName"].ToString() ?? "";

                string email =
                    user["Email"].ToString() ?? "";

                string phone =
                    user["PhoneNumber"].ToString() ?? "";

                string accountType =
                    user["AccountType"].ToString() ?? "";

                // Profile Header
                lblUserName.Text = fullName;
                lblEmail.Text = email;
                lblUserRole.Text = "● " + accountType;

                // Personal Information
                lblFullNameValue.Text = fullName;
                lblEmailValue.Text = email;
                lblPhoneValue.Text =
                    string.IsNullOrWhiteSpace(phone)
                    ? "Not provided"
                    : phone;

                lblRoleValue.Text = accountType;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to load profile: " + ex.Message);
            }
        }

        private void btnEditProfile_Click(object sender, EventArgs e)
        {
            using (EditProfileForm form = new EditProfileForm())
            {
                form.ShowDialog(this);
            }

          
            LoadUserProfile();
        }

        private void LoadProfileStatistics()
        {
            if (!UserSession.IsLoggedIn)
                return;

            try
            {
                DataTable dt = DatabaseHelper.ExecuteQuery(
                    @"SELECT
                (SELECT COUNT(*)
                 FROM dbo.Devices D
                 INNER JOIN dbo.Rooms R
                 ON D.RoomID = R.RoomID
                 WHERE R.UserID = @UserID
                 AND D.IsOnline = 1) AS ConnectedDevices,

                (SELECT COUNT(*)
                 FROM dbo.Rooms
                 WHERE UserID = @UserID) AS RoomsCount,

                (SELECT COUNT(*)
                 FROM dbo.Routines
                 WHERE UserID = @UserID
                 AND IsEnabled = 1) AS ActiveRoutines",

                    new SqlParameter("@UserID", UserSession.UserID)
                );

                if (dt.Rows.Count > 0)
                {
                    DataRow row = dt.Rows[0];

                    lblDevicesCount.Text =
                        row["ConnectedDevices"].ToString();

                    lblroomscount.Text =
                        row["RoomsCount"].ToString();

                    lblactiveroutinescount.Text =
                        row["ActiveRoutines"].ToString();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to load statistics: " + ex.Message);
            }
        }
    }
}