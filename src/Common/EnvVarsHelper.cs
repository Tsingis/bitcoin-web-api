namespace Common;

public static class EnvVarKeys
{
    public const string KeyVaultName = "KEY_VAULT_NAME";
    public const string UseJsonFormatting = "USE_JSON_FORMATTING";
    public const string UseOutputCache = "USE_OUTPUT_CACHE";
    public const string UseRateLimiter = "USE_RATE_LIMITER";
    public const string ApiUrl = "API_URL";
    public const string ShowMockServerLogs = "SHOW_MOCK_SERVER_LOGS";
    public const string TestingLogLevel = "TESTING_LOG_LEVEL";
    public const string EnableTestAppLogging = "ENABLE_TEST_APP_LOGGING";
}

public static class EnvVarUtils
{
    public static bool UseMockServer => IsMockApiUrl();

    public static bool ShowMockServerLogs =>
        bool.TryParse(Environment.GetEnvironmentVariable(EnvVarKeys.ShowMockServerLogs), out var value) && value;

    public static bool EnableTestAppLogging =>
        bool.TryParse(Environment.GetEnvironmentVariable(EnvVarKeys.EnableTestAppLogging), out var value) && value;

    public static bool UseJsonFormatting =>
        bool.TryParse(Environment.GetEnvironmentVariable(EnvVarKeys.UseJsonFormatting), out var value) && value;

    public static bool HasNoApiUrl()
    {
        var url = Environment.GetEnvironmentVariable(EnvVarKeys.ApiUrl);
        return string.IsNullOrEmpty(url);
    }

    public static bool IsMockApiUrl()
    {
        var url = Environment.GetEnvironmentVariable(EnvVarKeys.ApiUrl);
        return string.IsNullOrEmpty(url)
            || url.Contains("localhost", StringComparison.OrdinalIgnoreCase)
            || url.Contains("wiremock", StringComparison.OrdinalIgnoreCase);
    }
}
