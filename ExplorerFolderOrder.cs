// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 Lorea contributors
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Piccasa
{
    static class ExplorerFolderOrder
    {
        static readonly Guid TopLevelBrowser = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
        static readonly Guid ShellWindows = new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
        const uint AllItemsInViewOrder = 0x80000002;
        const uint FileSystemPath = 0x80058000;

        internal static async Task<string[]> ReadAsync(string directory, Func<string,bool> isSupported, IntPtr preferredWindow, CancellationToken cancellation)
        {
            var paths=await Task.Run(() => Directory.EnumerateFiles(directory).Where(path => {
                cancellation.ThrowIfCancellationRequested();
                return isSupported(path);
            }).ToArray(),cancellation).ConfigureAwait(false);
            using (var request=CancellationTokenSource.CreateLinkedTokenSource(cancellation)) {
                var shellCancellation=request.Token;
                var completion=new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
                var worker=new Thread(delegate() {
                    try { completion.TrySetResult(Sort(paths,VisiblePaths(directory,preferredWindow,shellCancellation))); }
                    catch (OperationCanceledException) { completion.TrySetCanceled(); }
                    catch (Exception) { completion.TrySetResult(Sort(paths,new string[0])); }
                }) { IsBackground=true };
                worker.SetApartmentState(ApartmentState.STA);
                worker.Start();
                var timeout=Task.Delay(2000,cancellation);
                if (await Task.WhenAny(completion.Task,timeout).ConfigureAwait(false)==completion.Task)
                    return await completion.Task.ConfigureAwait(false);
                request.Cancel();
                cancellation.ThrowIfCancellationRequested();
                return Sort(paths,new string[0]);
            }
        }

        static string[] Sort(IEnumerable<string> paths, IEnumerable<string> visible)
        {
            var remaining = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
            var ordered = new List<string>(remaining.Count);
            foreach (string path in visible)
                if (remaining.Remove(path)) ordered.Add(path);
            ordered.AddRange(remaining.OrderBy(Path.GetFileName,
                Comparer<string>.Create((left, right) => StrCmpLogicalW(left, right))));
            return ordered.ToArray();
        }

        static List<string> VisiblePaths(string directory, IntPtr preferredWindow, CancellationToken cancellation)
        {
            var ordered = new List<string>();
            object windowsObject=null;
            try {
                windowsObject=Activator.CreateInstance(Type.GetTypeFromCLSID(ShellWindows,true));
                dynamic windows=windowsObject;
                int count = windows.Count;
                var fallback=new List<int>();
                for (int i = 0; i < count; i++) {
                    cancellation.ThrowIfCancellationRequested();
                    object windowObject=null;
                    try {
                        windowObject=windows.Item(i);
                        if (windowObject==null) continue;
                        dynamic window=windowObject;
                        Uri location;
                        if (!Uri.TryCreate((string)window.LocationURL, UriKind.Absolute, out location) ||
                            !location.IsFile || !SameDirectory(location.LocalPath, directory)) continue;
                        if (preferredWindow==IntPtr.Zero || new IntPtr(Convert.ToInt64((object)window.HWND))==preferredWindow) {
                            if (ReadViewPaths(windowObject,ordered,cancellation)) return ordered;
                        } else fallback.Add(i);
                    } catch (COMException) { }
                    catch (InvalidCastException) { }
                    catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
                    finally { ReleaseShellObject(windowObject); }
                }
                foreach(int index in fallback) {
                    cancellation.ThrowIfCancellationRequested();
                    object windowObject=null;
                    try {
                        windowObject=windows.Item(index);
                        dynamic window=windowObject;
                        Uri location;
                        if (windowObject!=null && Uri.TryCreate((string)window.LocationURL,UriKind.Absolute,out location) &&
                            location.IsFile && SameDirectory(location.LocalPath,directory) &&
                            ReadViewPaths(windowObject,ordered,cancellation)) break;
                    } catch (COMException) { }
                    catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
                    finally { ReleaseShellObject(windowObject); }
                }
            } catch (COMException) { }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
            finally { ReleaseShellObject(windowsObject); }
            return ordered;
        }

        static bool ReadViewPaths(object window, List<string> ordered, CancellationToken cancellation)
        {
            var provider=window as IShellServiceProvider;
            if (provider==null) return false;
            object browserObject=null, viewObject=null, itemsObject=null;
            try {
                Guid service=TopLevelBrowser, browserId=typeof(IShellBrowser).GUID;
                if (provider.QueryService(ref service,ref browserId,out browserObject)<0) return false;
                var browser=browserObject as IShellBrowser;
                if (browser==null || browser.QueryActiveShellView(out viewObject)<0) return false;
                var view=viewObject as IFolderView;
                Guid itemsId=typeof(IShellItemArray).GUID;
                if (view==null || view.Items(AllItemsInViewOrder,ref itemsId,out itemsObject)<0) return false;
                var items=itemsObject as IShellItemArray;
                uint itemCount;
                if (items==null || items.GetCount(out itemCount)<0) return false;
                for (uint index=0; index<itemCount; index++) {
                    cancellation.ThrowIfCancellationRequested();
                    IShellItem item=null;
                    try {
                        string path;
                        if (items.GetItemAt(index,out item)>=0 && item!=null && item.GetDisplayName(FileSystemPath,out path)>=0)
                            ordered.Add(path);
                    } finally { ReleaseShellObject(item); }
                }
                return true;
            } finally {
                ReleaseShellObject(itemsObject);
                ReleaseShellObject(viewObject);
                ReleaseShellObject(browserObject);
            }
        }

        static void ReleaseShellObject(object value)
        {
            if (value!=null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
        }

        static bool SameDirectory(string left, string right)
        {
            return string.Equals(left.TrimEnd('\\', '/'), right.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int StrCmpLogicalW(string left, string right);
        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellServiceProvider
        {
            [PreserveSig] int QueryService(ref Guid service, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object result);
        }

        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellBrowser
        {
            // The first twelve methods are unused IOleWindow and IShellBrowser slots.
            void GetWindow();
            void ContextSensitiveHelp();
            void InsertMenusSB();
            void SetMenuSB();
            void RemoveMenusSB();
            void SetStatusTextSB();
            void EnableModelessSB();
            void TranslateAcceleratorSB();
            void BrowseObject();
            void GetViewStateStream();
            void GetControlWindow();
            void SendControlMsg();
            [PreserveSig] int QueryActiveShellView([MarshalAs(UnmanagedType.Interface)] out object view);
        }

        [ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFolderView
        {
            void GetCurrentViewMode();
            void SetCurrentViewMode();
            void GetFolder();
            void Item();
            void ItemCount();
            [PreserveSig] int Items(uint flags, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object items);
        }

        [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemArray
        {
            void BindToHandler();
            void GetPropertyStore();
            void GetPropertyDescriptionList();
            void GetAttributes();
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetItemAt(uint index, out IShellItem item);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler();
            void GetParent();
            [PreserveSig] int GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string path);
        }
    }
}
