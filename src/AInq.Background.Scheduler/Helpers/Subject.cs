// Copyright 2020 Anton Andryushchenko
// 
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// 
// http://www.apache.org/licenses/LICENSE-2.0
// 
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

namespace AInq.Background.Helpers;

internal sealed class Subject<T> : IObservable<T>
{
    private Subscriber[]? _subscribers = [];

    IDisposable IObservable<T>.Subscribe(IObserver<T> observer)
    {
        var subscriber = new Subscriber(observer ?? throw new ArgumentNullException(nameof(observer)), this);
        while (true)
        {
            var state = Volatile.Read(ref _subscribers);
            if (state is null) throw new InvalidOperationException("Completed");
            var subscribers = new Subscriber[state.Length + 1];
            if (state.Length > 0)
                Array.Copy(state, subscribers, state.Length);
            subscribers[state.Length] = subscriber;
            if (Interlocked.CompareExchange(ref _subscribers, subscribers, state) == state)
                return subscriber;
        }
    }

    public void OnCompleted()
    {
        while (true)
        {
            var state = Volatile.Read(ref _subscribers);
            if (state is null) throw new InvalidOperationException("Completed");
            if (Interlocked.CompareExchange(ref _subscribers, null, state) != state)
                continue;
            foreach (var subscriber in state)
                subscriber.OnCompleted();
            return;
        }
    }

    public void OnNext(T value)
    {
        var state = Volatile.Read(ref _subscribers);
        if (state is null) throw new InvalidOperationException("Completed");
        foreach (var subscriber in state)
            subscriber.OnNext(value);
    }

    private void Unsubscribe(Subscriber subscriber)
    {
        while (true)
        {
            var state = Volatile.Read(ref _subscribers);
            if (state is null || state.Length == 0) return;
            var index = Array.IndexOf(state, subscriber);
            if (index < 0) return;
            Subscriber[] subscribers;
            if (state.Length == 1)
            {
                subscribers = [];
            }
            else
            {
                subscribers = new Subscriber[state.Length - 1];
                Array.Copy(state, subscribers, index);
                Array.Copy(state, index + 1, subscribers, index, state.Length - index - 1);
            }
            if (Interlocked.CompareExchange(ref _subscribers, subscribers, state) == state) return;
        }
    }

    private sealed class Subscriber(IObserver<T> observer, Subject<T>? owner) : IDisposable
    {
        private Subject<T>? _owner = owner;

        void IDisposable.Dispose()
        {
            var owner = Interlocked.Exchange(ref _owner, null);
            owner?.Unsubscribe(this);
        }

        public void OnCompleted()
            => observer.OnCompleted();

        public void OnNext(T value)
            => observer.OnNext(value);
    }
}
