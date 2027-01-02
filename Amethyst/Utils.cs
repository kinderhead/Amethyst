using System.Reflection;

namespace Amethyst
{
    public static class Utils
    {
        public static string GetFormattedVersion()
        {
            var version = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version();
            return $"{version.Major}.{version.Minor}.{version.Build}";
        }
    }
}