namespace AdminTool.Configuration
{
    public class AppSettings
    {
        public ConnectionSettings Connection { get; set; } = new ConnectionSettings();
        public AdminCredentialsSettings AdminCredentials { get; set; } = new AdminCredentialsSettings();
    }

    public class ConnectionSettings
    {
        public string ServerAddress { get; set; } = "http://localhost:5001";
    }

    public class AdminCredentialsSettings
    {
        public string AppId { get; set; } = string.Empty;
        public string AppSecret { get; set; } = string.Empty;
    }
}
