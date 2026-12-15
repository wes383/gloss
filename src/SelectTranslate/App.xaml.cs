using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using SelectTranslate.Capture;
using SelectTranslate.Config;
using SelectTranslate.Interop;
using SelectTranslate.Localization;
using SelectTranslate.Services;
using SelectTranslate.Tray;
using SelectTranslate.Translation;

namespace SelectTranslate;

public partial class App : Application
{
    private SingleInstance? _singleInstance;
    private MessageWindow? _messageWindow;
    private ClipboardMonitor? _clipboardMonitor;
    private HotkeyManager? _hotkeyManager;
    private HttpClient? _httpClient;
    private TrayService? _trayService;
    private AppCoordinator? _coordinator;
    private bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        RegisterExceptionHandlers();
        LogService.Initialize();
        LogService.Info("Application starting.");

        try
        {
            _singleInstance = new SingleInstance();
            if (!_singleInstance.IsFirstInstance)
            {
                LogService.Info("Another instance is already running; exiting.");
                _singleInstance.Dispose();
                _singleInstance = null;
                Shutdown();
                return;
            }

            var configService = new ConfigService();
            var firstRun = !configService.Exists;
            var config = configService.Load();

            Loc.SetLanguage(config.UiLanguage);
            ThemeManager.Apply(config.Theme);
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            _messageWindow = new MessageWindow();
            _clipboardMonitor = new ClipboardMonitor(_messageWindow.Handle);
            _hotkeyManager = new HotkeyManager(_messageWindow.Handle);

            _httpClient = new HttpClient(new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            })
            {
                Timeout = TimeSpan.FromSeconds(120),
            };

            var cache = new TranslationCache(Path.Combine(ConfigService.LocalDataDirectory, "cache", "cache.json"));
            var capture = new TextCaptureService(_clipboardMonitor);

            _trayService = new TrayService(ShowInputFromTray, ShowSettingsFromTray, ExitApplication);
            _trayService.Initialize();

            _coordinator = new AppCoordinator(configService, _httpClient, cache, capture, _hotkeyManager, _trayService, config);
            _coordinator.Initialize();

            _singleInstance.Listen(() => Dispatcher.BeginInvoke(new Action(ShowInputFromTray)));

            if (firstRun || !config.IsConfigured)
            {
                _coordinator.ShowSettings();
            }
        }
        catch (Exception ex)
        {
            LogService.Error("Startup failed", ex);
            MessageBox.Show(ex.Message, "SelectTranslate", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

        try
        {
            _coordinator?.Dispose();
        }
        catch (Exception ex)
        {
            LogService.Error("Coordinator dispose failed", ex);
        }

        _hotkeyManager?.Dispose();
        _clipboardMonitor?.Dispose();

        try
        {
            _messageWindow?.Close();
        }
        catch
        {
            // Ignore.
        }

        _httpClient?.Dispose();
        _trayService?.Dispose();
        _singleInstance?.Dispose();
        LogService.Info("Application exited.");
        base.OnExit(e);
    }

    private void ShowInputFromTray()
    {
        _coordinator?.ShowInput();
    }

    private void ShowSettingsFromTray()
    {
        _coordinator?.ShowSettings();
    }

    private void ExitApplication()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        Shutdown();
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if ((e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color)
            && _coordinator?.CurrentConfig.Theme == "system")
        {
            Dispatcher.BeginInvoke(new Action(() => ThemeManager.Apply("system")));
        }
    }

    private void RegisterExceptionHandlers()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            LogService.Error("UI thread exception", args.Exception);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            LogService.Error("Unhandled exception", args.ExceptionObject as Exception);
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogService.Error("Unobserved task exception", args.Exception);
            args.SetObserved();
        };
    }
}
