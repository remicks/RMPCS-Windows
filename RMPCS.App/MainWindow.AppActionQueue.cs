using System.Windows;
using RMPCS.Core;
namespace RMPCS.App;
public partial class MainWindow
{
    private sealed record AppActionChoice(string Name, InstalledApp? App = null, WingetUpdate? Update = null);
    private readonly Queue<AppActionChoice> appActionQueue = new();
    private AppActionChoice? activeAppAction;
    private void AppsUninstall_Click(object sender, RoutedEventArgs e)
    {
        if(busy||activeAppAction is not null||appActionQueue.Count>0)return;
        var apps=CheckedApps;
        if(apps.Length==0){AppsActionStatus.Text="Check the apps you want to uninstall first.";return;}
        if(TestMode){TryUninstall(apps[0]);return;}
        foreach(var app in apps)appActionQueue.Enqueue(new(app.Name,App:app));
        StartNextAppAction();
    }
    private void ThirdPartyUpdate_Click(object sender,RoutedEventArgs e)
    {
        if(busy||activeAppAction is not null||appActionQueue.Count>0)return;
        var updates=wingetUpdates.Where(u=>pickedUpdates.Contains(u.Id)).DistinctBy(u=>u.Id).ToArray();
        if(updates.Length==0){ThirdPartyActionStatus.Text="Check the updates you want to install first.";return;}
        if(TestMode){TryUpdate(updates[0]);return;}
        foreach(var update in updates)appActionQueue.Enqueue(new(update.Name,Update:update));
        StartNextAppAction();
    }
    private void AppActionNext_Click(object sender,RoutedEventArgs e)
    {
        if(busy||TestMode)return;
        if(activeAppAction is not null && !Confirm($"Have you finished or closed every uninstaller, installer and console window for {activeAppAction.Name}?\n\nRMPCS can't see these separate windows. Choose Cancel if any are still working. The next app won't start until you confirm.","Start next app"))return;
        uninstallWatch?.Cancel();activeAppAction=null;StartNextAppAction();
    }
    private void StartNextAppAction()
    {
        if(TestMode||busy||activeAppAction is not null)return;
        if(appActionQueue.TryDequeue(out var item))
        {
            bool started=item.App is { } app?TryUninstall(app):item.Update is { } update&&TryUpdate(update);
            if(started)activeAppAction=item;
        }
        RefreshAppActions();
    }
    private void AppActionCancel_Click(object sender,RoutedEventArgs e)
    {
        appActionQueue.Clear();
        AppsActionStatus.Text=ThirdPartyActionStatus.Text="Waiting apps were removed from the queue. Any open uninstaller or installer keeps running in its own window.";
        RefreshAppActions();
    }
}
