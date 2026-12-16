using System.Collections.Concurrent;
using ORIO.Core.Contracts;

namespace ORIO.Desktop.Infrastructure;

public sealed class InMemoryEventBus : IEventBus
{
    private readonly ConcurrentDictionary<Type, List<Delegate>> _subscribers = new();
    private readonly Lock _syncLock = new();

    public void Publish<TEvent>(TEvent domainEvent) where TEvent : class
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        List<Delegate>? snapshot = null;
        lock (_syncLock)
        {
            if (_subscribers.TryGetValue(typeof(TEvent), out List<Delegate>? handlers) && handlers.Count > 0)
            {
                snapshot = [.. handlers];
            }
        }

        if (snapshot is null)
        {
            return;
        }

        foreach (Delegate handler in snapshot)
        {
            if (handler is Action<TEvent> typedHandler)
            {
                typedHandler(domainEvent);
            }
        }
    }

    public IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : class
    {
        ArgumentNullException.ThrowIfNull(handler);

        lock (_syncLock)
        {
            List<Delegate> handlers = _subscribers.GetOrAdd(typeof(TEvent), static _ => []);
            handlers.Add(handler);
        }

        return new Subscription(() =>
        {
            lock (_syncLock)
            {
                if (_subscribers.TryGetValue(typeof(TEvent), out List<Delegate>? handlers))
                {
                    handlers.Remove(handler);
                }
            }
        });
    }

    private sealed class Subscription : IDisposable
    {
        private Action? _unsubscribe;

        public Subscription(Action unsubscribe)
        {
            _unsubscribe = unsubscribe;
        }

        public void Dispose()
        {
            Interlocked.Exchange(ref _unsubscribe, null)?.Invoke();
        }
    }
}
