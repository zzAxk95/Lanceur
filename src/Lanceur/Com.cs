using System.Reflection;
using System.Runtime.ExceptionServices;

namespace Lanceur;

/// <summary>Appels aux composants de Windows par leur nom. Le mot-clé « dynamic » ferait la même chose, pour bien plus de mémoire.</summary>
public static class Com
{
    public static object Create(string progId) =>
        Activator.CreateInstance(Type.GetTypeFromProgID(progId, throwOnError: true)!)!;

    public static object Get(object target, string property) => Invoke(target, property, BindingFlags.GetProperty, []);

    public static object Call(object target, string method, params object[] arguments) => Invoke(target, method, BindingFlags.InvokeMethod, arguments);

    private static object Invoke(object target, string member, BindingFlags kind, object[] arguments)
    {
        try
        {
            return target.GetType().InvokeMember(member, kind, null, target, arguments)!;
        }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        {
            ExceptionDispatchInfo.Throw(error.InnerException); // Le vrai message, sans l'emballage de .NET.
            throw;
        }
    }
}

/// <summary>Exécute un travail hors de l'interface, sur un thread STA comme l'exigent les composants du Shell Windows.</summary>
public static class StaTask
{
    public static Task<T> Run<T>(Func<T> work)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { completion.SetResult(work()); }
            catch (Exception error) { completion.SetException(error); }
        })
        { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }
}
