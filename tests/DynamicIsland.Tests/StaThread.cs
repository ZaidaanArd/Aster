namespace DynamicIsland.Tests;

/// <summary>Runs WPF-touching test code on a dedicated STA thread.</summary>
internal static class StaThread
{
    public static T Run<T>(Func<T> action)
    {
        T result = default!;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = action();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null)
        {
            throw new AggregateException(error);
        }

        return result;
    }

    public static void Run(Action action) => Run(() =>
    {
        action();
        return 0;
    });
}
