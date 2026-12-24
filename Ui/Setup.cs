using System.Diagnostics;
using Microsoft.Win32;

namespace wtf.pana.usage;

// Locations and actions that the installer and uninstaller both need.
static class Setup {
 public const string Version = "1.0.0";
 public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Meter";
 public static readonly string InstallDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Meter");
 public static readonly string MenuLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Meter.lnk");
 public static readonly string StartupLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Meter.lnk");

 public static bool Inside(string path) =>
  path != null && Path.GetFullPath(path).StartsWith(InstallDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

 // Only one Meter can run at a time, so setup closes any copy, wherever it was started from.
 public static void StopMeter() {
  foreach (var name in new[] { "Meter", "Meter.Panel" })
   foreach (var process in Process.GetProcessesByName(name)) {
    try {
     if (process.Id == Environment.ProcessId) continue;
     var folder = Path.GetDirectoryName(process.MainModule?.FileName);
     if (folder == null || !File.Exists(Path.Combine(folder, "Meter.Panel.exe"))) continue;
     process.Kill(true);
     process.WaitForExit(3000);
    } catch { }
   }
 }

 public static void MakeShortcut(string link, string target) {
  var result = PowerShell("$s=(New-Object -ComObject WScript.Shell).CreateShortcut($env:MK_LINK);$s.TargetPath=$env:MK_TARGET;$s.WorkingDirectory=$env:MK_DIR;$s.Save()",
   ("MK_LINK", link), ("MK_TARGET", target), ("MK_DIR", Path.GetDirectoryName(target)));
  if (result.Code != 0) throw new IOException("Could not create the shortcut " + link);
 }

 // Deletes a shortcut only when it points at the installed copy.
 public static void RemoveShortcut(string link) {
  if (!File.Exists(link)) return;
  var result = PowerShell("(New-Object -ComObject WScript.Shell).CreateShortcut($env:MK_LINK).TargetPath", ("MK_LINK", link));
  if (result.Code == 0 && result.Output.Length > 0 && Inside(result.Output)) File.Delete(link);
 }

 public static void Register() {
  using var key = Registry.CurrentUser.CreateSubKey(UninstallKey);
  var panel = Path.Combine(InstallDir, "Meter.Panel.exe");
  key.SetValue("DisplayName", "Meter");
  key.SetValue("DisplayVersion", Version);
  key.SetValue("Publisher", "Panagiotis3149");
  key.SetValue("DisplayIcon", Path.Combine(InstallDir, "Meter.exe"));
  key.SetValue("InstallLocation", InstallDir);
  key.SetValue("UninstallString", "\"" + panel + "\" --uninstall");
  key.SetValue("EstimatedSize", (int)(new DirectoryInfo(InstallDir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024), RegistryValueKind.DWord);
  key.SetValue("NoModify", 1, RegistryValueKind.DWord);
  key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
 }

 public static Process StartPowerShell(string script, params (string Name, string Value)[] variables) {
  var info = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, WorkingDirectory = Path.GetTempPath() };
  info.ArgumentList.Add("-NoProfile");
  info.ArgumentList.Add("-Command");
  info.ArgumentList.Add(script);
  foreach (var (name, value) in variables) info.Environment[name] = value;
  return Process.Start(info);
 }

 static (int Code, string Output) PowerShell(string script, params (string, string)[] variables) {
  using var process = StartPowerShell(script, variables);
  var output = process.StandardOutput.ReadToEnd().Trim();
  process.WaitForExit();
  return (process.ExitCode, output);
 }
}
