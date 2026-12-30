using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.XamlTypeInfo;
using Microsoft.Windows.AppLifecycle;
using Windows.ApplicationModel.Activation;

namespace NebulaMediaManager;

/// <summary>XAML dosyası olmadan WinUI 3 uygulaması. Tür bilgisi WinUI'nin kendi sağlayıcısından gelir.</summary>
public sealed partial class App : Application, IXamlMetadataProvider
{
    private readonly XamlControlsXamlMetaDataProvider _metadata = new();
    private MainWindow? _window;

    [STAThread]
    private static void Main()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        // Uygulama tepside gizliyken yeniden açılırsa ikinci kopya yerine var olan pencere gösterilir.
        var main = AppInstance.FindOrRegisterForKey("main");
        if (!main.IsCurrent)
        {
            var activation = AppInstance.GetCurrent().GetActivatedEventArgs();
            Task.Run(async () => await main.RedirectActivationToAsync(activation)).Wait();
            return;
        }
        Start(callback =>
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            new App();
        });
    }

    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        // Vurgu rengi uygulama simgesiyle uyumlu mordur; düğme, geçiş ve seçimlerin hepsi buradan türer.
        foreach (var (key, color) in Palette.Accent) Resources[key] = color;
        Resources.MergedDictionaries.Add(new XamlControlsResources());
        _window = new MainWindow(Environment.GetCommandLineArgs().Skip(1).ToArray());
        _window.Activate();
        AppInstance.GetCurrent().Activated += (_, e) =>
        {
            var files = e.Data is ILaunchActivatedEventArgs launch ? SplitArguments(launch.Arguments).Where(File.Exists).ToList() : [];
            // Dosya olmayan ilk öğe uygulamanın kendi yoludur.
            files.RemoveAll(f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
            _window.DispatcherQueue.TryEnqueue(() => _window.Open(files));
        };
    }

    private static string[] SplitArguments(string commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine)) return [];
        var list = CommandLineToArgv(commandLine, out int count);
        try { return Enumerable.Range(0, count).Select(i => Marshal.PtrToStringUni(Marshal.ReadIntPtr(list, i * nint.Size))!).ToArray(); }
        finally { LocalFree(list); }
    }

    [DllImport("shell32", EntryPoint = "CommandLineToArgvW", CharSet = CharSet.Unicode)] private static extern nint CommandLineToArgv(string text, out int count);
    [DllImport("kernel32")] private static extern nint LocalFree(nint memory);

    public IXamlType GetXamlType(Type type) => _metadata.GetXamlType(type);
    public IXamlType GetXamlType(string fullName) => _metadata.GetXamlType(fullName);
    public XmlnsDefinition[] GetXmlnsDefinitions() => _metadata.GetXmlnsDefinitions();
}
