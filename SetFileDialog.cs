using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TldItemSpawner;

internal static class SetFileDialog
{
    internal static Task<string?> Show(string title, string directory, string? suggestedName, CancellationToken cancellation)
    {
        if (OperatingSystem.IsWindows())
            return Windows.Show(title, directory, suggestedName, cancellation);
        if (OperatingSystem.IsMacOS())
        {
            return Task.Run(() => Run("/usr/bin/osascript", cancellation, "-e", MacScript, title, directory,
                suggestedName ?? ""), cancellation);
        }
        if (OperatingSystem.IsLinux())
            return Task.Run(() => ShowLinux(title, directory, suggestedName, cancellation), cancellation);
        return Task.FromException<string?>(new PlatformNotSupportedException("A file chooser is unavailable on this platform."));
    }

    private const string MacScript = @"
on run argv
    set dialogTitle to item 1 of argv
    set startFolder to (POSIX file (item 2 of argv)) as alias
    set fileName to item 3 of argv
    try
        if fileName is """" then
            set chosen to choose file of type {""public.json"", ""json""} with prompt dialogTitle default location startFolder
        else
            set chosen to choose file name with prompt dialogTitle default name fileName default location startFolder
        end if
        return POSIX path of chosen
    on error number -128
        return """"
    end try
end run";

    private static async Task<string?> ShowLinux(string title, string directory, string? suggestedName, CancellationToken cancellation)
    {
        bool save = suggestedName != null;
        string start = suggestedName != null ? Path.Combine(directory, suggestedName)
            : Path.EndsInDirectorySeparator(directory) ? directory : directory + Path.DirectorySeparatorChar;
        string? desktop = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP");
        bool preferKde = desktop?.Contains("KDE", StringComparison.OrdinalIgnoreCase) == true;
        try { return await (preferKde ? Kde() : Gtk()).ConfigureAwait(false); }
        catch (Exception error) when (error is Win32Exception or IOException)
        {
            return await (preferKde ? Gtk() : Kde()).ConfigureAwait(false);
        }

        Task<string?> Kde() => Run("kdialog", cancellation, "--title", title,
            save ? "--getsavefilename" : "--getopenfilename", start, "JSON (*.json)");

        Task<string?> Gtk() => save
            ? Run("zenity", cancellation, "--file-selection", "--save", "--confirm-overwrite", $"--title={title}", $"--filename={start}", "--file-filter=JSON | *.json *.JSON")
            : Run("zenity", cancellation, "--file-selection", $"--title={title}", $"--filename={start}", "--file-filter=JSON | *.json *.JSON");
    }

    private static async Task<string?> Run(string executable, CancellationToken cancellation, params string[] arguments)
    {
        cancellation.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (string argument in arguments)
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start) ?? throw new IOException($"Could not start {executable}.");
        using var registration = cancellation.Register(() =>
        {
            try { process.Kill(); }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
        });
        var output = ReadDialogOutput(process.StandardOutput, cancellation);
        var errors = ReadDialogOutput(process.StandardError, cancellation);
        await Task.WhenAll(output, errors, process.WaitForExitAsync(cancellation)).ConfigureAwait(false);
        cancellation.ThrowIfCancellationRequested();
        string message = await errors.ConfigureAwait(false);
        if (process.ExitCode == 1 && executable != "/usr/bin/osascript" &&
            !message.Contains("display", StringComparison.OrdinalIgnoreCase) &&
            !message.Contains("platform plugin", StringComparison.OrdinalIgnoreCase))
            return null;
        if (process.ExitCode != 0)
            throw new IOException($"{executable} exited with code {process.ExitCode}: {message.Trim()}");
        string path = (await output.ConfigureAwait(false)).TrimEnd('\r', '\n');
        return path.Length == 0 ? null : path;
    }

    private static async Task<string> ReadDialogOutput(StreamReader reader, CancellationToken cancellation)
    {
        var result = new StringBuilder();
        var buffer = new char[1024];
        int read;
        while ((read = await reader.ReadAsync(buffer.AsMemory(), cancellation).ConfigureAwait(false)) != 0)
            result.Append(buffer, 0, read);
        return result.ToString();
    }

    [SupportedOSPlatform("windows")]
    private static class Windows
    {
        private const uint OverwritePrompt = 0x00000002;
        private const uint HideReadOnly = 0x00000004;
        private const uint NoChangeDirectory = 0x00000008;
        private const uint PathMustExist = 0x00000800;
        private const uint FileMustExist = 0x00001000;
        private const uint Explorer = 0x00080000;
        private const int FileBufferCharacters = 32768;

        internal static Task<string?> Show(string title, string directory, string? suggestedName, CancellationToken cancellation)
        {
            IntPtr owner = GetActiveWindow();
            if (owner == IntPtr.Zero)
            {
                IntPtr foreground = GetForegroundWindow();
                if (GetWindowThreadProcessId(foreground, out uint processId) != 0 && processId == Environment.ProcessId)
                    owner = foreground;
            }

            var result = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try { result.SetResult(Choose(owner, title, directory, suggestedName, cancellation)); }
                catch (OperationCanceledException) { result.SetCanceled(cancellation); }
                catch (Exception error) { result.SetException(error); }
            }) { IsBackground = true, Name = "Item Spawner file dialog" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return result.Task;
        }

        private static string? Choose(IntPtr owner, string title, string directory, string? suggestedName, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            bool save = suggestedName != null;
            string workingDirectory = Directory.GetCurrentDirectory();
            IntPtr buffer = IntPtr.Zero;
            IntPtr filter = IntPtr.Zero;
            try
            {
                buffer = Marshal.AllocHGlobal(FileBufferCharacters * sizeof(char));
                filter = Marshal.StringToHGlobalUni("JSON (*.json)\0*.json\0\0");
                char[] initial = ((suggestedName ?? "") + '\0').ToCharArray();
                Marshal.Copy(initial, 0, buffer, initial.Length);
                var options = new OpenFileName
                {
                    Size = (uint)Marshal.SizeOf<OpenFileName>(),
                    Owner = owner,
                    Filter = filter,
                    FilterIndex = 1,
                    FileName = buffer,
                    MaxFile = FileBufferCharacters,
                    InitialDirectory = directory,
                    Title = title,
                    Flags = Explorer | NoChangeDirectory | HideReadOnly | PathMustExist | (save ? OverwritePrompt : FileMustExist),
                    DefaultExtension = "json"
                };
                if (save ? GetSaveFileNameW(ref options) : GetOpenFileNameW(ref options))
                    return Marshal.PtrToStringUni(buffer);
                uint error = CommDlgExtendedError();
                if (error != 0)
                    throw new IOException($"Windows file chooser returned 0x{error:X}.");
                return null;
            }
            finally
            {
                Marshal.FreeHGlobal(filter);
                Marshal.FreeHGlobal(buffer);
                // Some versions of the Open dialog change the process directory despite OFN_NOCHANGEDIR.
                if (Directory.GetCurrentDirectory() != workingDirectory)
                    Directory.SetCurrentDirectory(workingDirectory);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OpenFileName
        {
            public uint Size;
            public IntPtr Owner;
            public IntPtr Instance;
            public IntPtr Filter;
            public IntPtr CustomFilter;
            public uint MaxCustomFilter;
            public uint FilterIndex;
            public IntPtr FileName;
            public uint MaxFile;
            public IntPtr FileTitle;
            public uint MaxFileTitle;
            public string? InitialDirectory;
            public string? Title;
            public uint Flags;
            public ushort FileOffset;
            public ushort FileExtension;
            public string? DefaultExtension;
            public IntPtr CustomData;
            public IntPtr Hook;
            public IntPtr Template;
            public IntPtr Reserved;
            public uint Reserved2;
            public uint ExtendedFlags;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetOpenFileNameW([In, Out] ref OpenFileName data);

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSaveFileNameW([In, Out] ref OpenFileName data);

        [DllImport("comdlg32.dll", ExactSpelling = true)]
        private static extern uint CommDlgExtendedError();

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern IntPtr GetActiveWindow();

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    }
}
