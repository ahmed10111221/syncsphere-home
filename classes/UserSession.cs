namespace WinFormsApp2.classes
{
    public static class UserSession
    {
        public static int UserID { get; private set; }

        public static string FullName { get; private set; }
            = string.Empty;

        public static string Email { get; private set; }
            = string.Empty;

        public static bool IsLoggedIn => UserID > 0;

        public static void Login(
            int userID,
            string fullName,
            string email)
        {
            UserID = userID;
            FullName = fullName;
            Email = email;
        }

        public static void Logout()
        {
            UserID = 0;
            FullName = string.Empty;
            Email = string.Empty;
        }
    }
}