using System.Runtime.InteropServices;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinRT;
using Window = Microsoft.UI.Xaml.Window;

namespace wtf.pana.usage;

// A borderless, rounded acrylic window with the popup's colors.
class SetupWindow : Window {
 [DllImport("user32")] static extern int GetWindowLongW(nint h, int index);
 [DllImport("user32")] static extern int SetWindowLongW(nint h, int index, int value);
 [DllImport("user32")] static extern int SetWindowRgn(nint h, nint region, bool redraw);
 [DllImport("user32")] static extern uint GetDpiForWindow(nint h);
 [DllImport("user32")] static extern bool ReleaseCapture();
 [DllImport("user32")] static extern nint SendMessageW(nint h, uint message, nint w, nint l);

 protected readonly StackPanel content = new() { Spacing = 10, Margin = new Thickness(0, 22, 0, 0) };
 protected readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.85, Margin = new Thickness(0, 18, 0, 0) };
 protected readonly ProgressBar progress = new() { IsIndeterminate = true, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 14, 0, 0) };
 protected readonly Button primary = new() { MinWidth = 116, CornerRadius = new CornerRadius(6) };
 protected readonly Button secondary = new() { MinWidth = 92, CornerRadius = new CornerRadius(6) };
 readonly nint hwnd;
 readonly Windows.UI.Color tint;
 readonly DesktopAcrylicController acrylic;

 public SetupWindow(string title, string heading, string subtitle) {
  Title = title;
  var presenter = OverlappedPresenter.Create();
  AppWindow.SetPresenter(presenter);
  presenter.IsResizable = false;
  presenter.IsMaximizable = false;
  presenter.SetBorderAndTitleBar(false, false);
  hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
  SetWindowLongW(hwnd, -16, GetWindowLongW(hwnd, -16) & ~0x00c40000);
  SetWindowLongW(hwnd, -20, GetWindowLongW(hwnd, -20) & ~0x20301);

  var accent = new Windows.UI.ViewManagement.UISettings().GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent);
  tint = Windows.UI.Color.FromArgb(255, (byte)(13 + accent.R * .32), (byte)(15 + accent.G * .32), (byte)(19 + accent.B * .32));
  if (DesktopAcrylicController.IsSupported()) {
   acrylic = new DesktopAcrylicController { TintColor = tint, TintOpacity = .36f, LuminosityOpacity = .32f, FallbackColor = tint };
   acrylic.SetSystemBackdropConfiguration(new SystemBackdropConfiguration { IsInputActive = true, Theme = SystemBackdropTheme.Dark });
   acrylic.AddSystemBackdropTarget(this.As<ICompositionSupportsSystemBackdrop>());
  }

  var name = new TextBlock { Text = title, FontSize = 12, Opacity = 0.7, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
  var close = new Button { Content = new FontIcon { Glyph = "\uE8BB", FontSize = 10 }, Width = 40, Height = 32, Padding = new Thickness(0), BorderThickness = new Thickness(0), Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 4, 8, 0), CornerRadius = new CornerRadius(6) };
  Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(close, "Close window");
  close.Click += (_, _) => Close();
  var bar = new Grid { Height = 40, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
  bar.Children.Add(name);
  bar.PointerPressed += (_, _) => { ReleaseCapture(); SendMessageW(hwnd, 0xA1, 2, 0); };

  var page = new StackPanel { Margin = new Thickness(28, 8, 28, 0) };
  page.Children.Add(new TextBlock { Text = heading, FontSize = 28, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
  page.Children.Add(new TextBlock { Text = subtitle, Opacity = 0.7, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
  page.Children.Add(content);
  page.Children.Add(status);
  page.Children.Add(progress);

  var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 24, 22) };
  buttons.Children.Add(secondary);
  buttons.Children.Add(primary);

  var root = new Grid { RequestedTheme = ElementTheme.Dark, Background = new SolidColorBrush(Windows.UI.Color.FromArgb(146, tint.R, tint.G, tint.B)), RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }, new RowDefinition { Height = GridLength.Auto } } };
  root.Children.Add(bar);
  root.Children.Add(close);
  root.Children.Add(page); Grid.SetRow(page, 1);
  root.Children.Add(buttons); Grid.SetRow(buttons, 2);
  root.Loaded += (_, _) => Shape();
  Content = root;

  var scale = GetDpiForWindow(hwnd) / 96d;
  var width = (int)Math.Round(440 * scale);
  var height = (int)Math.Round(420 * scale);
  var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
  AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height));
  AppWindow.Changed += (_, e) => { if (e.DidPositionChange) Shape(); };
  Closed += (_, _) => acrylic?.Dispose();
 }

 void Shape() {
  var size = AppWindow.Size;
  SetWindowRgn(hwnd, Corners.Make(hwnd, size.Width, size.Height, GetDpiForWindow(hwnd) / 96d, tint.R, tint.G, tint.B), true);
 }

 // Casting the AccentButtonStyle resource throws under NativeAOT, so set the button's brushes instead.
 protected void Accent() {
  var light = new Windows.UI.ViewManagement.UISettings().GetColorValue(Windows.UI.ViewManagement.UIColorType.AccentLight2);
  foreach (var (state, opacity) in new[] { ("", 1d), ("PointerOver", .9), ("Pressed", .8) }) {
   primary.Resources["ButtonBackground" + state] = new SolidColorBrush(light) { Opacity = opacity };
   primary.Resources["ButtonForeground" + state] = new SolidColorBrush(Microsoft.UI.Colors.Black);
  }
 }
}
