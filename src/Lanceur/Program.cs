using System.Runtime.CompilerServices;

namespace Lanceur;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args is [WhisperProcess.Argument, var language, var model]) WhisperProcess.Serve(language, model);
        else RunApp();
    }

    /// <summary>À part, pour que le processus de dictée ne charge pas WPF.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RunApp()
    {
        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
