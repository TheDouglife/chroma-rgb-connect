// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.SDK.OpenRGB.Internal.Windows;
using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ChromaConnect.SDK.OpenRGB.Internal;

internal sealed partial class OpenRGBManager : IDisposable
{
    private static bool Is32Bit => nint.Size == 4;

    private Process? _process;
    private readonly Job _job;
    private readonly string _configFilePath = Path.Combine(OpenRGBConstants.ConfigPath, "OpenRGB.json");

    public OpenRGBManager()
    {
        // Closing the job ends every process in it, so it must only ever hold the engine and never this process.
        _job = new();

        CreateConfigFolder();
    }

    private static void CreateConfigFolder()
    {
        if (Directory.Exists(OpenRGBConstants.ConfigPath))
        {
            return;
        }

        Directory.CreateDirectory(OpenRGBConstants.ConfigPath);

        if (OpenRGBConstants.ConfigPath == OpenRGBConstants.UserConfigPath || !Directory.Exists(OpenRGBConstants.UserConfigPath))
        {
            return;
        }

        // Keep the LED counts that were set before. Only data files are copied, never plugins.
        foreach (var file in Directory.EnumerateFiles(OpenRGBConstants.UserConfigPath))
        {
            if (Path.GetExtension(file).ToLowerInvariant() is ".json" or ".ors")
            {
                File.Copy(file, Path.Combine(OpenRGBConstants.ConfigPath, Path.GetFileName(file)));
            }
        }
    }

    public void UpdateConfigFile(JsonNode config)
    {
        var newJson = config.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true
        });

        File.WriteAllText(_configFilePath, newJson);
    }

    public void Start()
    {
        if (_process == null)
        {
            var process = CreateProcess();

            try
            {
                process.Start();
                _job.AssignProcess(process);
            }
            catch
            {
                process.Dispose();
                throw;
            }

            _process = process;
        }
    }

    public void Stop()
    {
        if (_process != null)
        {
            TryKill(_process);
            _process = null;
        }

        var processes = Process.GetProcessesByName("ChromaConnect.OpenRGB");

        foreach (var process in processes)
        {
            TryKill(process);
        }
    }

    private static void TryKill(Process process)
    {
        using (process)
        {
            try
            {
                process.Kill();
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                // The process already exited, or it belongs to another user.
            }
        }
    }

    public void Dispose()
    {
        Stop();

        _job.Dispose();

        GC.SuppressFinalize(this);
    }

    private static Process CreateProcess()
    {
        var process = new Process();

        var configPath = OpenRGBConstants.ConfigPath;

        var arguments = new string[]
        {
            "--server",
            "--server-host 127.0.0.1",
            $"--server-port {OpenRGBConstants.PortNumber}",
            "--noautoconnect",
            $"--config \"{configPath}\""
        };

        process.StartInfo.FileName = FindExecutablePath();
        process.StartInfo.UseShellExecute = false;
        process.StartInfo.CreateNoWindow = true;
        process.StartInfo.Arguments = string.Join(' ', arguments);

        return process;
    }

    private static string FindExecutablePath()
    {
        var assemblyPath = AppContext.BaseDirectory;
        var runtimeIdentifier = Is32Bit ? "win-x86" : "win-x64";

        var searchPaths = new List<string>()
        {
            Path.Combine(assemblyPath, "ChromaConnect.OpenRGB.exe"),
            Path.Combine(assemblyPath, "runtimes", runtimeIdentifier, "native", "ChromaConnect.OpenRGB.exe")
        };

        foreach (var searchPath in searchPaths)
        {
            if (File.Exists(searchPath))
            {
                return searchPath;
            }
        }

        throw new OpenRGBEngineMissingException("The OpenRGB engine is missing from the installation. Reinstall Chroma RGB Connect to restore it.");
    }
}
