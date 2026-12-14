namespace SunamoWinStd;

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// Waits until the user has not touched the keyboard or mouse for a while, so work disturbing the computer (e.g. switching a VPN) does not happen under their hands.
/// </summary>
public static class UserIdle
{
    /// <summary>Minutes without input required when the settings file says nothing else.</summary>
    public const int DefaultMinutes = 10;

    /// <summary>Time since the last keyboard or mouse input of the signed-in user.</summary>
    public static TimeSpan Elapsed()
    {
        var info = new LastInputInfo { Size = (uint)Marshal.SizeOf(typeof(LastInputInfo)) };
        return GetLastInputInfo(ref info)
            ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Time))
            : throw new InvalidOperationException($"GetLastInputInfo failed with error {Marshal.GetLastWin32Error()}.");
    }

    /// <summary>
    /// Returns once there was no input for the required time; zero or less returns at once. The required time is read again on every check,
    /// so a changed setting applies to a running wait, and <paramref name="waiting"/> is told the required and the already idle time.
    /// </summary>
    public static async Task WaitAsync(Func<int> requiredMinutes, Action<int, TimeSpan>? waiting = null, CancellationToken cancellation = default)
    {
        while (true)
        {
            cancellation.ThrowIfCancellationRequested();
            var minutes = requiredMinutes();
            var idle = Elapsed();
            if (minutes <= 0 || idle >= TimeSpan.FromMinutes(minutes))
            {
                return;
            }

            waiting?.Invoke(minutes, idle);
            await Task.Delay(TimeSpan.FromSeconds(5), cancellation).ConfigureAwait(false);
        }
    }

    /// <summary>Reads the required minutes from the settings file; a missing file or value gives <see cref="DefaultMinutes"/>.</summary>
    public static int LoadMinutes(string file)
    {
        if (!File.Exists(file))
        {
            return DefaultMinutes;
        }

        var match = Regex.Match(File.ReadAllText(file), "\"idleMinutes\"\\s*:\\s*(\\d{1,4})");
        return match.Success ? int.Parse(match.Groups[1].Value) : DefaultMinutes;
    }

    /// <summary>Writes the required minutes to the settings file.</summary>
    public static void SaveMinutes(string file, int minutes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.WriteAllText(file, "{\"idleMinutes\":" + Math.Max(0, minutes) + "}");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint Size;
        public uint Time;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetLastInputInfo(ref LastInputInfo info);
}
