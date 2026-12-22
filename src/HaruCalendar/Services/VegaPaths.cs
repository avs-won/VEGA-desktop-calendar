using System.IO;

namespace HaruCalendar.Services;

internal static class VegaPaths
{
    private const string TestDataDirectoryVariable = "VEGA_TEST_DATA_DIRECTORY";

    public static bool IsIsolated => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(TestDataDirectoryVariable));

    public static string DataDirectory
    {
        get
        {
            var testDirectory = Environment.GetEnvironmentVariable(TestDataDirectoryVariable);
            return !string.IsNullOrWhiteSpace(testDirectory)
                ? Path.GetFullPath(testDirectory)
                : Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "HaruCalendar");
        }
    }
}
