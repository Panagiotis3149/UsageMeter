using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;

namespace wtf.pana.usage;

// Runs from the installed Meter.Panel.exe, so setup adds no second copy of the runtime.
sealed class UninstallWindow : SetupWindow {
 readonly CheckBox settings = new() { Content = "Also delete my settings and saved usage data", Padding = new Thickness(8, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
 bool done;

 public UninstallWindow() : base("Uninstall Meter", "Uninstall Meter", "Removes the app, its shortcuts and its entry in Windows settings.") {
  content.Children.Add(settings);
  primary.Content = "Uninstall";
  Accent();
  secondary.Content = "Cancel";
  secondary.Click += (_, _) => Close();
  primary.Click += async (_, _) => {
   if (done) { Close(); return; }
   await RunAsync();
  };
  var installed = string.Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), Setup.InstallDir, StringComparison.OrdinalIgnoreCase);
  primary.IsEnabled = installed;
  if (!installed) status.Text = "This copy of Meter was not installed by Meter Setup, so there is nothing to remove.";
  Closed += (_, _) => { if (done) DeleteInstallFolder(); };
 }

 async Task RunAsync() {
  var removeSettings = settings.IsChecked == true;
  primary.IsEnabled = false;
  secondary.Visibility = Visibility.Collapsed;
  progress.Visibility = Visibility.Visible;
  status.Text = "Uninstalling...";
  try {
   await Task.Run(() => Remove(removeSettings));
   done = true;
   content.Visibility = Visibility.Collapsed;
   status.Text = "Meter is uninstalled.";
   primary.Content = "Close";
  } catch (Exception e) {
   status.Text = "Uninstall failed. " + e.Message;
   secondary.Visibility = Visibility.Visible;
   secondary.Content = "Close";
  }
  progress.Visibility = Visibility.Collapsed;
  primary.IsEnabled = true;
 }

 static void Remove(bool removeSettings) {
  Setup.StopMeter();
  Setup.RemoveShortcut(Setup.MenuLink);
  Setup.RemoveShortcut(Setup.StartupLink);
  if (removeSettings) {
   Registry.CurrentUser.DeleteSubKeyTree(@"Software\UsageMeter", false);
   if (Directory.Exists(Data.Folder)) Directory.Delete(Data.Folder, true);
  }
  Registry.CurrentUser.DeleteSubKeyTree(Setup.UninstallKey, false);
 }

 // A running program cannot delete itself, so PowerShell removes the folder after this process exits.
 static void DeleteInstallFolder() =>
  Setup.StartPowerShell("Wait-Process -Id $env:MK_PID -Timeout 60 -ErrorAction SilentlyContinue; Start-Sleep 1; Remove-Item -LiteralPath $env:MK_DIR -Recurse -Force",
   ("MK_PID", Environment.ProcessId.ToString()), ("MK_DIR", Setup.InstallDir));
}
