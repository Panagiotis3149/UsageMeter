using System.Diagnostics;
using System.IO.Compression;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinRT;
using Window = Microsoft.UI.Xaml.Window;

namespace wtf.pana.usage.Installer;

static class Program {
 [STAThread] static void Main() {
  ComWrappersSupport.InitializeComWrappers();
  Application.Start(_ => {
   SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
   new SetupApp();
  });
 }
}

sealed partial class SetupApp : Application {
 Window window;
 public SetupApp() => InitializeComponent();
 protected override void OnLaunched(LaunchActivatedEventArgs args) {
  window = new InstallWindow();
  window.Activate();
 }
}

sealed class InstallWindow : SetupWindow {
 readonly CheckBox startWithWindows = new() { Content = "Start Meter when Windows starts", IsChecked = true, Padding = new Thickness(8, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
 readonly CheckBox startMenu = new() { Content = "Add a Start menu shortcut", IsChecked = true, Padding = new Thickness(8, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
 bool done, failed;

 public InstallWindow() : base("Meter Setup", "Meter", "Remaining AI usage on your taskbar.") {
  content.Children.Add(startWithWindows);
  content.Children.Add(startMenu);
  content.Children.Add(new TextBlock { Text = "Installs to " + Setup.InstallDir, Opacity = 0.6, FontSize = 12, TextWrapping = TextWrapping.Wrap });
  primary.Content = "Install";
  Accent();
  secondary.Content = "Cancel";
  secondary.Click += (_, _) => Close();
  primary.Click += async (_, _) => {
   if (failed) { Close(); return; }
   if (done) { Launch(); Close(); return; }
   await InstallAsync();
  };
 }

 async Task InstallAsync() {
  // Read the controls here. They cannot be read from the background thread.
  var menu = startMenu.IsChecked == true;
  var startup = startWithWindows.IsChecked == true;
  primary.IsEnabled = false;
  secondary.Visibility = Visibility.Collapsed;
  progress.Visibility = Visibility.Visible;
  status.Text = "Installing...";
  try {
   await Task.Run(() => Install(menu, startup));
   done = true;
   content.Visibility = Visibility.Collapsed;
   status.Text = "Meter is installed. You can remove it in Windows Settings under Apps.";
   primary.Content = "Launch Meter";
   secondary.Content = "Close";
   secondary.Visibility = Visibility.Visible;
  } catch (Exception e) {
   failed = true;
   status.Text = "Install failed. " + e.Message;
   primary.Content = "Close";
  }
  progress.Visibility = Visibility.Collapsed;
  primary.IsEnabled = true;
 }

 static void Install(bool menu, bool startup) {
  Setup.StopMeter();
  Directory.CreateDirectory(Setup.InstallDir);
  using var stream = typeof(InstallWindow).Assembly.GetManifestResourceStream("payload.zip") ?? throw new IOException("The installer has no files to install.");
  using var buffer = new MemoryStream();
  stream.CopyTo(buffer);
  buffer.Position = 0;
  using (var zip = new ZipArchive(buffer, ZipArchiveMode.Read)) {
   foreach (var entry in zip.Entries) {
    if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\')) continue;
    var destination = Path.GetFullPath(Path.Combine(Setup.InstallDir, entry.FullName));
    if (!Setup.Inside(destination)) throw new IOException("Unsafe path in the installer files.");
    Directory.CreateDirectory(Path.GetDirectoryName(destination));
    entry.ExtractToFile(destination, true);
   }
  }
  var exe = Path.Combine(Setup.InstallDir, "Meter.exe");
  if (menu) Setup.MakeShortcut(Setup.MenuLink, exe); else Setup.RemoveShortcut(Setup.MenuLink);
  if (startup) Setup.MakeShortcut(Setup.StartupLink, exe); else Setup.RemoveShortcut(Setup.StartupLink);
  Setup.Register();
 }

 void Launch() => Process.Start(new ProcessStartInfo(Path.Combine(Setup.InstallDir, "Meter.exe")) { WorkingDirectory = Setup.InstallDir, UseShellExecute = true });
}
