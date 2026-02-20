using System;
using Microsoft.UI.Dispatching;

namespace HackerNews.Windows.Helpers;

public static class DispatcherQueueExtensions
{
    public static Task EnqueueAsync(this DispatcherQueue dispatcherQueue, Action callback)
    {
        if (dispatcherQueue.HasThreadAccess)
        {
            callback();
            return Task.CompletedTask;
        }

        var tcs = new TaskCompletionSource<object?>();
        dispatcherQueue.TryEnqueue(() =>
        {
            try
            {
                callback();
                tcs.SetResult(null);
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });

        return tcs.Task;
    }
}

