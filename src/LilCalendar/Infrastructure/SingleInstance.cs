using System.Threading;

namespace LilCalendar.Infrastructure;

/// <summary>
/// Keeps one LilCalendar window per Windows session. A second launch asks the first one to come forward
/// and then exits. The named event doubles as the ownership marker, so no separate mutex is needed.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private const string EventName = @"Local\LilCalendar.Activate";

    private readonly EventWaitHandle activateEvent;
    private readonly RegisteredWaitHandle registration;

    private SingleInstance(EventWaitHandle activateEvent, Action onActivate)
    {
        this.activateEvent = activateEvent;
        registration = ThreadPool.RegisterWaitForSingleObject(
            activateEvent, (_, _) => onActivate(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Returns null when another instance already owns the session; that instance has been signaled.</summary>
    public static SingleInstance? TryStart(Action onActivate)
    {
        var handle = new EventWaitHandle(false, EventResetMode.AutoReset, EventName, out var createdNew);
        if (createdNew)
        {
            return new SingleInstance(handle, onActivate);
        }

        // Let the running instance take the foreground; this process was just launched by the user and may grant it.
        NativeMethods.AllowSetForegroundWindow(NativeMethods.ASFW_ANY);
        handle.Set();
        handle.Dispose();
        return null;
    }

    public void Dispose()
    {
        registration.Unregister(null);
        activateEvent.Dispose();
    }
}
