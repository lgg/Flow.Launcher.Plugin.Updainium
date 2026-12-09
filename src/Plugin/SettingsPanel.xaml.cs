using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;

namespace Flow.Launcher.Plugin.Updainium;

public partial class SettingsPanel : UserControl
{
    private readonly Func<IntegrationSettings,Task> save;
    internal SettingsPanel(IntegrationSettings settings,Func<IntegrationSettings,Task> save)
    {
        this.save=save;
        InitializeComponent();
        Gui.Text=settings.GuiPath;
        Cli.Text=settings.CliPath;
    }
    private void BrowseGui(object sender,RoutedEventArgs e)=>Browse(Gui);
    private void BrowseCli(object sender,RoutedEventArgs e)=>Browse(Cli);
    private static void Browse(TextBox target)
    {
        var dialog=new OpenFileDialog{Filter="Executable (*.exe)|*.exe",CheckFileExists=true,Multiselect=false};
        if(dialog.ShowDialog()==true) target.Text=dialog.FileName;
    }
    private async void Save(object sender,RoutedEventArgs e)
    {
        SaveButton.IsEnabled=false;
        try
        {
            string gui=Gui.Text.Trim(),cli=Cli.Text.Trim();
            await Task.Run(()=>
            {
                if(gui.Length!=0) IntegrationClient.RequireExe(gui);
                if(cli.Length!=0) IntegrationClient.RequireExe(cli);
            });
            await save(new(gui,cli));
            StatusText.Text="Saved. Use upd status to verify the integration.";
        }
        catch(InvalidOperationException ex){StatusText.Text=ex.Message;}
        catch{StatusText.Text="Could not save settings. Check the selected paths and try again.";}
        finally{SaveButton.IsEnabled=true;}
    }
}
