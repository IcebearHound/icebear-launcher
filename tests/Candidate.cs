using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal static class Candidate
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static Assembly build;
    private static Type Ice(string name) => build.GetType("Ice." + name, true);
    private static object Invoke(Type type, string name, object instance, params object[] args) =>
        type.GetMethod(name, All).Invoke(instance, args);
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    private static void Render(Window window, string path)
    {
        var view = (FrameworkElement)window.Content;
        var size = new Size(window.Width, window.Height);
        // Complete the desktop and poster SizeChanged passes even without a live window.
        for (int i = 0; i < 3; i++)
        {
            view.Measure(size);
            view.Arrange(new Rect(size));
            view.UpdateLayout();
        }
        var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = File.Create(path);
        encoder.Save(output);
    }

    private static void Upgrade(string oldSetup, string home, string manifest)
    {
        var old = Assembly.LoadFile(oldSetup);
        var oldDisk = old.GetType("Ice.Disk");
        oldDisk.GetField("Home").SetValue(null, home);
        var oldCatalog = old.GetType("Ice.Catalog");
        var release = old.GetType("Ice.Fmt").GetMethod("Parse").MakeGenericMethod(oldCatalog.GetNestedType("Release"))
            .Invoke(null, new object[] { File.ReadAllText(manifest) });
        var asset = Invoke(oldCatalog, "Launcher", null, release);
        var hash = ((string)asset.GetType().GetProperty("digest").GetValue(asset)).Substring(7);
        string cached = Path.Combine(home, "IcebearSetup-" + hash.Substring(0, 16) + ".exe");
        File.Copy(build.Location, cached);
        var accepted = (string)Invoke(old.GetType("Ice.App"), "FetchUpgrade", null, release,
            Activator.CreateInstance(old.GetType("Ice.Transfer")), old.GetName().Version.ToString(3));
        Require(accepted == cached, "Previous client rejected candidate");
        string target = (string)Ice("App").GetProperty("Target").GetValue(null);
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        File.Copy(oldSetup, target);
        void Replace(Action activate) => Invoke(Ice("App"), "ReplaceLauncher", null, activate);
        try { Replace(() => throw new InvalidOperationException("rollback")); }
        catch (TargetInvocationException e) when (e.InnerException.Message == "rollback") { }
        Require(AssemblyName.GetAssemblyName(target).Version == old.GetName().Version, "Rollback failed");
        Replace(() => Require(AssemblyName.GetAssemblyName(target).Version == build.GetName().Version, "Wrong version"));
        Require((string)Invoke(Ice("Fmt"), "FileSha", null, target) == hash, "Replaced file differs");
        Console.WriteLine("Previous updater accepted candidate; activation rollback and replacement passed.");
    }

    // Exercise the actual candidate in a fresh STA process, without touching the user's installer registration.
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            build = Assembly.LoadFrom(Path.GetFullPath(args[0]));
            string home = Path.GetFullPath(args[1]);
            Directory.CreateDirectory(home);
            Ice("Disk").GetField("Home").SetValue(null, home);
            Ice("App").GetProperty("Folder").SetValue(null, Path.Combine(home, "App"));
            if (args[2] == "upgrade")
            {
                Upgrade(Path.GetFullPath(args[3]), home, Path.Combine(Path.GetDirectoryName(build.Location), "icebear-update.json"));
                return 0;
            }

            bool setup = args[2] == "setup";
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var app = new Application();
            System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var shell = Ice("Shell");
            File.WriteAllText(Path.Combine(home, "library.json"), "{\"reduceMotion\":true,\"followLauncher\":true}");
            var window = (Window)Activator.CreateInstance(shell, new object[] { setup });
            if (setup) Invoke(shell, "Installer", window, false);
            else
            {
                var sources = Ice("VersionSources");
                string info = File.ReadAllText(args[3]);
                object instance = Activator.CreateInstance(sources, All, null,
                    new object[] { new Func<string>(() => info), null, null, null }, null);
                var task = (Task)Invoke(shell, "RefreshChannels", window, false, instance);
                var timer = Stopwatch.StartNew();
                while (!task.IsCompleted && timer.Elapsed.TotalSeconds < 25)
                    Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
                Require(task.IsCompleted, "Refresh timed out");
                task.GetAwaiter().GetResult();
                string error = (string)shell.GetField("lastError", All).GetValue(window);
                Require(string.IsNullOrEmpty(error), "Refresh failed: " + error);
                if (args[2] == "floor") Invoke(shell, "Select", window, "floor");
                if (args[2] == "library" && shell.GetMethod("OpenLibrary", All) != null)
                {
                    Render(window, Path.Combine(Path.GetDirectoryName(args[4]), "preview-home.png"));
                    Invoke(shell, "OpenLibrary", window);
                }
            }
            Render(window, args[4]);
            Console.WriteLine(window.Title + " " + build.GetName().Version.ToString(3) + " " + args[2]);
            app.Shutdown();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.GetBaseException().ToString());
            return 1;
        }
    }
}
