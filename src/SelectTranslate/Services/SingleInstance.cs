using System;
using System.Threading;

namespace SelectTranslate.Services;

public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\SelectTranslate.SingleInstance";
    private const string EventName = @"Local\SelectTranslate.Activate";

    private Mutex? _mutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _registeredWait;

    public bool IsFirstInstance { get; }

    public SingleInstance()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        IsFirstInstance = createdNew;

        if (createdNew)
        {
            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
            return;
        }

        // Another instance is running: wake it up and exit.
        try
        {
            using var existing = EventWaitHandle.OpenExisting(EventName);
            existing.Set();
        }
        catch (Exception ex)
        {
            LogService.Warn("Failed to signal existing instance: " + ex.Message);
        }

        try
        {
            _mutex.Dispose();
        }
        catch
        {
            // Ignore.
        }

        _mutex = null;
    }

    public void Listen(Action onActivated)
    {
        if (_activateEvent == null)
        {
            return;
        }

        _registeredWait = ThreadPool.RegisterWaitForSingleObject(
            _activateEvent,
            (_, _) => onActivated(),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
    }

    public void Dispose()
    {
        try
        {
            _registeredWait?.Unregister(null);
        }
        catch
        {
            // Ignore.
        }

        _activateEvent?.Dispose();

        if (_mutex != null)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch
            {
                // Ignore.
            }

            _mutex.Dispose();
            _mutex = null;
        }
    }
}
