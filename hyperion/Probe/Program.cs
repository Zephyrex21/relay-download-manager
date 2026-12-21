using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Relay.Core;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length!=3 || !RuntimeInformation.ProcessArchitecture.ToString().Equals(args[0],
                StringComparison.OrdinalIgnoreCase)) return 2;
        try
        {
            var snapshot = LegacySnapshot.Stage(args[1],args[2]);
            var app = new Application();
            var grid = new DataGrid {ItemsSource=snapshot.Items, IsReadOnly=true};
            var window = new Window {Title="Relay compatibility check", Width=680, Height=260,
                Content=grid,ShowInTaskbar=false,ShowActivated=false,Left=-5000,Top=-5000,
                WindowStartupLocation=WindowStartupLocation.Manual};
            bool rendered=false;
            window.ContentRendered += (_,_) => {
                rendered=grid.Items.Count==snapshot.Items.Count && grid.ActualWidth>0;
                window.Close();
            };
            app.Run(window);
            if (!rendered) return 3;
            Console.WriteLine($"PASS {args[0]} WPF, {snapshot.Items.Count} active entries, {snapshot.Archived} archived, {snapshot.Digests.Count} verified files");
            return 0;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or System.Xml.XmlException)
        {
            Console.Error.WriteLine("Snapshot withheld: "+ex.GetType().Name);
            return 4;
        }
    }
}
