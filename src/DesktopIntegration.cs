using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LiteDesk {
    /// <summary>Opt-in shell actions. Indexing and drawing never invoke any of these actions.</summary>
    public static class DesktopIntegration {
        const string RunSubkey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        internal const string RunValue = "Hong.LiteDesk.Autostart";
        static readonly char[] Bad = new[] { '"', '<', '>', '|', '*', '?', ':' };

        public static Rectangle Clamp(Rectangle desired, IEnumerable<Rectangle> workAreas) {
            long width = Math.Max(1, desired.Width), height = Math.Max(1, desired.Height);
            long x = desired.X, y = desired.Y;
            Rectangle best = new Rectangle(0, 0, 1280, 720);
            long maxArea = -1; double nearest = double.MaxValue;
            if (workAreas != null) foreach (Rectangle area in workAreas) {
                if (area.Width <= 0 || area.Height <= 0) continue;
                long l = area.X, t = area.Y, r = l + area.Width, b = t + area.Height;
                long overlap = Math.Max(0L, Math.Min(r,x+width) - Math.Max(l,x)) *
                               Math.Max(0L, Math.Min(b,y+height) - Math.Max(t,y));
                double cx = x + width * .5, cy = y + height * .5;
                double dx = Math.Max(0,Math.Max(l-cx,cx-r)), dy = Math.Max(0,Math.Max(t-cy,cy-b));
                double distance = dx*dx + dy*dy;
                if (overlap > maxArea || (overlap == maxArea && distance < nearest)) {
                    maxArea = overlap; nearest = distance; best = area;
                }
            }
            int w = (int)Math.Min(width,best.Width), h = (int)Math.Min(height,best.Height);
            int px = (int)Math.Max(best.X,Math.Min(x,(long)best.X+best.Width-w));
            int py = (int)Math.Max(best.Y,Math.Min(y,(long)best.Y+best.Height-h));
            return new Rectangle(px,py,w,h);
        }

        internal static string NormalizeLocal(string path) {
            if (String.IsNullOrWhiteSpace(path) || path.Length < 3 ||
                !((path[0] >= 'A' && path[0] <= 'Z') || (path[0] >= 'a' && path[0] <= 'z')) ||
                path[1] != ':' || (path[2] != '\\' && path[2] != '/')) throw new ArgumentException("请选择本机磁盘的完整路径。");
            string p = path.Replace('/','\\');
            string[] parts = p.Substring(3).Split('\\');
            for (int i=0; i<parts.Length; i++) {
                string part = parts[i];
                if (part.Length == 0 && i == parts.Length-1) continue;
                if (part.Length == 0 || part == "." || part == ".." || part.EndsWith(".",StringComparison.Ordinal) ||
                    part.EndsWith(" ",StringComparison.Ordinal) || part.IndexOfAny(Bad) >= 0) throw new ArgumentException("文件路径中含有无效字符或路径段。");
                foreach (char c in part) if (c < 32) throw new ArgumentException("文件路径中含有控制字符。");
                string stem = part.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
                if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL" ||
                    stem == "CONIN$" || stem == "CONOUT$" || stem == "CLOCK$" ||
                    (stem.Length == 4 && (stem.StartsWith("COM",StringComparison.Ordinal) || stem.StartsWith("LPT",StringComparison.Ordinal)) &&
                      "0123456789¹²³".IndexOf(stem[3]) >= 0)) throw new ArgumentException("不支持系统设备路径。");
            }
            string full = Path.GetFullPath(p);
            return full.Length > 3 ? full.TrimEnd('\\') : full;
        }
        internal static bool AllowAttributes(FileAttributes value, bool ancestor) {
            return (value & (FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.Device)) == 0 &&
                   (!ancestor || (value & FileAttributes.Directory) != 0);
        }
        internal static string ExistingLocal(string path) {
            string full = NormalizeLocal(path), root = Path.GetPathRoot(full);
            DriveType type = new DriveInfo(root).DriveType;
            if (type != DriveType.Fixed && type != DriveType.Removable && type != DriveType.CDRom && type != DriveType.Ram)
                throw new IOException("此操作只支持本机磁盘。");
            if (full.Length <= root.Length) throw new IOException("请选择文件或普通文件夹，而不是磁盘根目录。");
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\');
            if (windows.Length != 0 && (String.Equals(full,windows,StringComparison.OrdinalIgnoreCase) ||
                full.StartsWith(windows+"\\",StringComparison.OrdinalIgnoreCase))) throw new IOException("不操作 Windows 系统目录。");
            string[] parts = full.Substring(root.Length).Split('\\'); string current = root;
            for (int i=0;i<parts.Length;i++) {
                current = Path.Combine(current,parts[i]);
                if (!AllowAttributes(File.GetAttributes(current),i+1 < parts.Length))
                    throw new IOException("不打开系统文件、重解析点或其子项。");
            }
            return full;
        }
        public static void Open(DeskItem item) {
            if (item == null) throw new ArgumentNullException("item");
            string path = ExistingLocal(item.Path);
            // No cmd.exe, arguments, parsing of shortcuts, or fallback command. Shell handles associations.
            using (Process launched = Process.Start(new ProcessStartInfo { FileName=path, UseShellExecute=true, Verb="open" })) { }
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int SHParseDisplayName(string name,IntPtr binding,out IntPtr pidl,uint inMask,out uint outFlags);
        [DllImport("shell32.dll",ExactSpelling=true)] static extern IntPtr ILFindLastID(IntPtr pidl);
        [DllImport("shell32.dll",ExactSpelling=true)]
        static extern int SHOpenFolderAndSelectItems(IntPtr parent,uint count,[In] IntPtr[] children,uint flags);
        public static void Reveal(DeskItem item) {
            if (item == null) throw new ArgumentNullException("item");
            string path = ExistingLocal(item.Path); IntPtr parent = IntPtr.Zero, entry = IntPtr.Zero;
            try {
                uint flags;
                Marshal.ThrowExceptionForHR(SHParseDisplayName(Path.GetDirectoryName(path),IntPtr.Zero,out parent,0,out flags));
                Marshal.ThrowExceptionForHR(SHParseDisplayName(path,IntPtr.Zero,out entry,0,out flags));
                IntPtr child = ILFindLastID(entry);
                if (child==IntPtr.Zero) throw new IOException("无法在资源管理器中定位。");
                Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(parent,1,new[]{child},0));
            } finally {
                if(entry!=IntPtr.Zero) Marshal.FreeCoTaskMem(entry);
                if(parent!=IntPtr.Zero) Marshal.FreeCoTaskMem(parent);
            }
        }

        internal static string MakeCommand(string exe) {
            string path=NormalizeLocal(exe);
            if (!String.Equals(Path.GetExtension(path),".exe",StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("启动项须指向简境桌面的 EXE。");
            if(path.Length+2>260) throw new ArgumentException("程序路径过长，不能安全写入 Windows 启动项。");
            return "\""+path+"\"";
        }
        // 0 no change, 1 create, -1 remove, 2 a foreign value is present and must be preserved.
        internal static int StartupAction(bool exists,object value,RegistryValueKind kind,string expected,bool enable) {
            if(!exists) return enable?1:0;
            if(kind!=RegistryValueKind.String || !String.Equals(value as string,expected,StringComparison.Ordinal)) return 2;
            return enable?0:-1;
        }
        static int GetAction(RegistryKey key,string expected,bool enable) {
            if(key==null) return enable?1:0;
            object missing=new object(), value=key.GetValue(RunValue,missing,RegistryValueOptions.DoNotExpandEnvironmentNames);
            bool exists=!Object.ReferenceEquals(missing,value);
            return StartupAction(exists,value,exists?key.GetValueKind(RunValue):RegistryValueKind.None,expected,enable);
        }
        public static bool StartupEnabled(string exe) {
            string expected=MakeCommand(exe);
            using (var key=Registry.CurrentUser.OpenSubKey(RunSubkey,false)) return GetAction(key,expected,false)==-1;
        }
        public static void SetStartup(string exe,bool enabled) {
            string expected=MakeCommand(exe);
            if(enabled) {
                string full=ExistingLocal(exe);
                if ((File.GetAttributes(full) & FileAttributes.Directory)!=0) throw new IOException("程序路径不能是文件夹。");
            }
            using (var key=enabled?Registry.CurrentUser.CreateSubKey(RunSubkey):Registry.CurrentUser.OpenSubKey(RunSubkey,true)) {
                int action=GetAction(key,expected,enabled);
                if(action==2) throw new InvalidOperationException("同名启动项指向别的程序或旧路径，已保留原项；请先在启动项中核对。");
                if(action==1) key.SetValue(RunValue,expected,RegistryValueKind.String);
                else if(action==-1) key.DeleteValue(RunValue,false);
            }
        }
    }

    /// <summary>Message-only window on the UI thread. No hooks, services, or persistent registration.</summary>
    public sealed class DeskHotkeys : IDisposable {
        sealed class KeyWindow : NativeWindow {
            const int WM_HOTKEY=0x0312;
            internal Action Search,Toggle;
            protected override void WndProc(ref Message m) {
                if(m.Msg==WM_HOTKEY) {
                    Action act=m.WParam==new IntPtr(1)?Search:(m.WParam==new IntPtr(2)?Toggle:null);
                    try{if(act!=null) act();}catch(Exception e){Trace.TraceWarning("LiteDesk hotkey: {0}",e.GetType().Name);}
                    return;
                }
                base.WndProc(ref m);
            }
        }
        [DllImport("user32.dll",SetLastError=true)] [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
        [DllImport("user32.dll",SetLastError=true)] [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool UnregisterHotKey(IntPtr window,int id);
        KeyWindow win;
        public bool SearchRegistered{get;private set;}
        public bool ToggleRegistered{get;private set;}
        public DeskHotkeys(Action search,Action toggle) {
            if(search==null && toggle==null) return;
            try {
                win=new KeyWindow{Search=search,Toggle=toggle};
                win.CreateHandle(new CreateParams{Caption="LiteDesk.Hotkeys",Parent=new IntPtr(-3)});
                const uint mods=0x4003; // MOD_NOREPEAT | MOD_CONTROL | MOD_ALT
                if(search!=null) SearchRegistered=RegisterHotKey(win.Handle,1,mods,(uint)Keys.Space);
                if(toggle!=null) ToggleRegistered=RegisterHotKey(win.Handle,2,mods,(uint)Keys.G);
            }catch(Win32Exception){Dispose();}catch(ExternalException){Dispose();}catch(InvalidOperationException){Dispose();}
        }
        public void Dispose() {
            KeyWindow window=win;win=null;
            if(window==null) return;
            if(window.Handle!=IntPtr.Zero){
                if(SearchRegistered) UnregisterHotKey(window.Handle,1);
                if(ToggleRegistered) UnregisterHotKey(window.Handle,2);
                window.DestroyHandle();
            }
            SearchRegistered=false;ToggleRegistered=false;window.Search=null;window.Toggle=null;
        }
    }
}
