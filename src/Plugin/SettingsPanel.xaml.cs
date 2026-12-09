using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;

namespace Flow.Launcher.Plugin.Updainium;

public partial class SettingsPanel:UserControl
{
    private readonly Func<IntegrationSettings,Task> save;
    internal SettingsPanel(IntegrationSettings settings,Func<IntegrationSettings,Task> save)
    {
        this.save=save;InitializeComponent();Gui.Text=settings.GuiPath;Cli.Text=settings.CliPath;
    }
    private void BrowseGui(object sender,RoutedEventArgs e)=>Browse(Gui,"updainium.exe");
    private void BrowseCli(object sender,RoutedEventArgs e)=>Browse(Cli,"updainium-cli.exe");
    private static void Browse(TextBox target,string filename)
    {
        var dialog=new OpenFileDialog{Filter=filename+"|"+filename,CheckFileExists=true,Multiselect=false,FileName=filename};
        if(dialog.ShowDialog()==true)target.Text=dialog.FileName;
    }
    private async void Save(object sender,RoutedEventArgs e)
    {
        SaveButton.IsEnabled=false;Gui.IsEnabled=false;Cli.IsEnabled=false;GuiBrowse.IsEnabled=false;CliBrowse.IsEnabled=false;
        try
        {
            await save(new(Gui.Text.Trim(),Cli.Text.Trim()));
            StatusText.Text="Saved. Use upd status to verify the integration.";
        }
        catch(InvalidOperationException ex){StatusText.Text=ex.Message;}
        catch{StatusText.Text="Could not save settings. Check the selected paths and try again.";}
        finally{SaveButton.IsEnabled=true;Gui.IsEnabled=true;Cli.IsEnabled=true;GuiBrowse.IsEnabled=true;CliBrowse.IsEnabled=true;}
    }
}
