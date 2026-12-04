// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 Lorea contributors
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Piccasa
{
    sealed class UpdateNotifications
    {
        const string Settings=@"HKEY_CURRENT_USER\Software\Piccasa\Preferences\Updates";
        const string LastSuccess="LastSuccessfulCheckUtc";
        const string LastAttempt="LastAttemptUtc";
        const string Automatic="AutomaticChecks";
        const string Available="AvailableVersion";
        const string Notified="NotifiedVersion";
        static readonly TimeSpan Interval=TimeSpan.FromDays(7);
        static readonly TimeSpan RetryInterval=TimeSpan.FromDays(1);
        readonly DispatcherTimer startup=new DispatcherTimer(DispatcherPriority.Background) { Interval=TimeSpan.FromSeconds(20) };
        Viewer viewer;
        Version available;
        Updates.Update knownUpdate;
        bool ready, promptQueued, prompting, managerOpened;
        internal bool AutomaticChecks { get; private set; }

        internal UpdateNotifications()
        {
            available=NewerVersion(ReadSetting(Available) as string);
            AutomaticChecks=ReadAutomaticChecks();
            startup.Tick+=OnStartup;
        }

        internal void Attach(Viewer next)
        {
            if(viewer!=null) viewer.Activated-=OnActivated;
            viewer=next;
            viewer.Activated+=OnActivated;
            viewer.SetUpdateBadge(available);
        }

        internal void Start() { if(AutomaticChecks) startup.Start(); }

        internal void SetAutomaticChecks(bool enabled)
        {
            AutomaticChecks=enabled;
            TrySettings(delegate {
                Registry.SetValue(Settings,Automatic,enabled ? 1 : 0,RegistryValueKind.DWord);
                return true;
            },250);
            if(!enabled) startup.Stop();
            else startup.Start();
        }

        internal void Detach(Viewer leaving)
        {
            if(viewer!=leaving) return;
            startup.Stop();
            viewer.Activated-=OnActivated;
            viewer=null;
        }

        async void OnStartup(object sender, EventArgs e)
        {
            startup.Stop();
            bool checkedAutomatically=false;
            try {
                var update=await Task.Run(() => {
                    checkedAutomatically=TryReserveCheck(DateTime.UtcNow);
                    if(!checkedAutomatically) return null;
                    var result=Updates.Check();
                    SaveResult(result,false,DateTime.UtcNow);
                    return result;
                });
                if(checkedAutomatically) ApplyResult(update);
            } catch {
                // Preserve the last known release if the scheduled check could not reach GitHub.
            }
            ready=true;
            QueuePrompt();
        }

        internal void RecordManual(Updates.Update update)
        {
            ApplyResult(update);
            DateTime completed=DateTime.UtcNow;
            Task.Run(() => SaveResult(update,true,completed));
        }

        internal Updates.Update OpenManager()
        {
            managerOpened=true;
            Version version=available;
            if(knownUpdate!=null && knownUpdate.Version==version)
                Task.Run(() => MarkNotified(version,false));
            return knownUpdate;
        }

        void ApplyResult(Updates.Update update)
        {
            knownUpdate=update;
            available=update==null ? null : update.Version;
            if(viewer!=null) viewer.SetUpdateBadge(available);
        }

        static void SaveResult(Updates.Update update,bool manual,DateTime completed)
        {
            Version version=update==null ? null : update.Version;
            string value=version==null ? "" : version.ToString();
            TrySettings(delegate {
                long last=ReadSetting(LastSuccess) as long? ?? 0;
                if(last<=completed.Ticks || last>DateTime.UtcNow.Ticks) {
                    Registry.SetValue(Settings,Available,value);
                    Registry.SetValue(Settings,LastSuccess,completed.Ticks,RegistryValueKind.QWord);
                }
                if(manual && version!=null && ShouldNotify(version,ReadSetting(Notified) as string))
                    Registry.SetValue(Settings,Notified,value);
                return true;
            },500);
        }

        internal void QueuePrompt()
        {
            if(promptQueued || viewer==null || prompting) return;
            promptQueued=true;
            viewer.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate {
                promptQueued=false;
                TryNotify();
            }));
        }

        void TryNotify()
        {
            var owner=viewer;
            var version=available;
            if(!ready || !AutomaticChecks || managerOpened || prompting || owner==null ||
                !owner.CanPromptForUpdate || version==null || !MarkNotified(version,true)) return;
            prompting=true;
            try {
                if (ShowPrompt(owner,version)==true) owner.OpenAvailableUpdate(knownUpdate);
            } finally { prompting=false; }
        }

        static bool MarkNotified(Version version,bool automatically)
        {
            return TrySettings(delegate {
                if(automatically && !ReadAutomaticChecks()) return false;
                if(!ShouldNotify(version,ReadSetting(Notified) as string)) return false;
                Registry.SetValue(Settings,Notified,version.ToString());
                return true;
            },automatically ? 0 : 250);
        }

        void OnActivated(object sender,EventArgs e) { QueuePrompt(); }

        static bool ReadAutomaticChecks() { return (ReadSetting(Automatic) as int? ?? 1)!=0; }

        static bool TryReserveCheck(DateTime now)
        {
            return TrySettings(delegate {
                long success=ReadSetting(LastSuccess) as long? ?? 0;
                long attempt=ReadSetting(LastAttempt) as long? ?? 0;
                if(!ReadAutomaticChecks() || !IsCheckDue(now,success,attempt)) return false;
                Registry.SetValue(Settings,LastAttempt,now.Ticks,RegistryValueKind.QWord);
                return true;
            });
        }

        internal static bool IsCheckDue(DateTime now,long success,long attempt)
        {
            return Elapsed(now,success,Interval) && Elapsed(now,attempt,RetryInterval);
        }

        static bool Elapsed(DateTime now,long last,TimeSpan delay)
        {
            return last<=0 || last>now.Ticks || now.Ticks-last>=delay.Ticks;
        }

        internal static Version NewerVersion(string value)
        {
            Version version;
            return Version.TryParse(value,out version) &&
                version>new Version(Updates.InstalledVersion.ToString(3)) ? version : null;
        }

        internal static bool ShouldNotify(Version version,string notified)
        {
            Version previous;
            return !Version.TryParse(notified,out previous) || version>previous;
        }

        static object ReadSetting(string name)
        {
            try { return Registry.GetValue(Settings,name,null); }
            catch (UnauthorizedAccessException) { return null; }
            catch (System.Security.SecurityException) { return null; }
            catch (IOException) { return null; }
        }

        static bool TrySettings(Func<bool> change,int timeout=0)
        {
            try {
                using(var gate=new Mutex(false,@"Local\Lorea.UpdateNotifications")) {
                    try { if(!gate.WaitOne(timeout)) return false; }
                    catch (AbandonedMutexException) { }
                    try { return change(); }
                    finally { gate.ReleaseMutex(); }
                }
            } catch (UnauthorizedAccessException) { return false; }
            catch (System.Security.SecurityException) { return false; }
            catch (IOException) { return false; }
        }

        static bool? ShowPrompt(Viewer owner,Version version)
        {
            var prompt=new Window {
                Owner=owner, Title="Actualizaciones de Lorea", Width=420,
                SizeToContent=SizeToContent.Height, WindowStartupLocation=WindowStartupLocation.CenterOwner,
                ResizeMode=ResizeMode.NoResize, ShowInTaskbar=false
            };
            var content=new StackPanel { Margin=new Thickness(20) };
            prompt.Content=content;
            content.Children.Add(new TextBlock {
                Text="Está disponible Lorea "+version+". ¿Quieres abrir el gestor de actualizaciones?",
                TextWrapping=TextWrapping.Wrap
            });
            var actions=new StackPanel {
                Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(0,16,0,0)
            };
            var no=new Button { Content="No, gracias", IsCancel=true, MinWidth=90, Margin=new Thickness(0,0,8,0) };
            var yes=new Button { Content="Actualizar", MinWidth=90 };
            yes.Click+=delegate { prompt.DialogResult=true; };
            actions.Children.Add(no);
            actions.Children.Add(yes);
            content.Children.Add(actions);
            if(owner.IsDarkTheme) {
                prompt.Background=ViewerTheme.Canvas;
                prompt.Foreground=ViewerTheme.Ink;
                var template=Viewer.MakeButtonTemplate(4);
                foreach(var button in new[] { no,yes }) {
                    button.Background=ViewerTheme.Surface;
                    button.Foreground=ViewerTheme.Ink;
                    button.BorderBrush=ViewerTheme.Edge;
                    button.BorderThickness=new Thickness(1);
                    button.Template=template;
                }
                prompt.SourceInitialized+=delegate { ViewerTheme.ApplyTitleBar(prompt,true); };
            }
            return prompt.ShowDialog();
        }
    }
}
