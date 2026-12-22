using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyVersion("2.0.1.0")]
[assembly: AssemblyProduct("Codex Switcher")]
class Setup {
    static readonly string[] files = { "Switcher.exe", "Sidebar.exe", "Setup.exe" };
    static string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "CodexSwitcher");
    static string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
    static string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
    static bool testing;

    static void Shortcut(string folder, string label, string file, string arguments, bool remove) {
        string path = Path.Combine(folder, label + ".lnk");
        if (remove && !File.Exists(path)) return;
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link = shell.CreateShortcut(path);
        string target = Path.Combine(directory, file);
        if (File.Exists(path) && !String.Equals(link.TargetPath, target, StringComparison.OrdinalIgnoreCase)) {
            if (remove) return;
            throw new IOException("已存在其他程序的快捷方式，请先重命名该快捷方式。\n" + path);
        }
        if (remove) { File.Delete(path); return; }
        link.TargetPath = target;
        link.WorkingDirectory = directory;
        link.Arguments = arguments;
        link.Save();
    }
    static void Links(bool remove, bool auto) {
        Shortcut(programs, "Codex Switcher", files[0], "", remove);
        Shortcut(programs, "Codex Switcher - 侧栏", files[1], "", remove);
        Shortcut(programs, "Codex Switcher - 卸载", files[2], "/uninstall", remove);
        Shortcut(startup, "Codex Switcher Sidebar", files[1], "", remove || !auto);
    }
    static void CloseTools() {
        foreach (string file in new[]{"Switcher.exe","Sidebar.exe"}) {
            foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(file))) {
                try {
                    if (!String.Equals(process.MainModule.FileName, Path.Combine(directory,file), StringComparison.OrdinalIgnoreCase)) continue;
                    if (file=="Switcher.exe") process.CloseMainWindow();
                    else process.Kill();
                    if (!process.WaitForExit(4000)) throw new IOException("请等账号操作完成并关闭管理器后重试。");
                } catch (InvalidOperationException) {}
            }
        }
    }
    static void Install(bool auto) {
        Directory.CreateDirectory(directory);
        var assembly = Assembly.GetExecutingAssembly();
        string stage = Path.Combine(directory,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        int changed=0;
        bool keepStage=false;
        string[] links={
            Path.Combine(programs,"Codex Switcher.lnk"),
            Path.Combine(programs,"Codex Switcher - 侧栏.lnk"),
            Path.Combine(programs,"Codex Switcher - 卸载.lnk"),
            Path.Combine(startup,"Codex Switcher Sidebar.lnk")
        };
        bool linksStarted=false;
        try {
            foreach (string file in files) {
                string path=Path.Combine(stage,file);
                if (file=="Setup.exe") File.Copy(assembly.Location,path);
                else using (var input=assembly.GetManifestResourceStream(file))
                     using (var output=File.Create(path)) input.CopyTo(output);
            }
            CloseTools();
            foreach (string file in files) {
                string dest=Path.Combine(directory,file);
                string source=Path.Combine(stage,file);
                if (File.Exists(dest)) File.Replace(source,dest,source+".old");
                else File.Move(source,dest);
                changed++;
            }
            foreach(string link in links) {
                if(File.Exists(link))File.Copy(link,Path.Combine(stage,Path.GetFileName(link)));
            }
            linksStarted=true;
            Links(false,auto);
        } catch {
            keepStage=true;
            for (int i=changed-1;i>=0;i--) {
                string dest=Path.Combine(directory,files[i]);
                string backup=Path.Combine(stage,files[i]+".old");
                if (File.Exists(backup)) File.Replace(backup,dest,null);
                else File.Delete(dest);
            }
            if(linksStarted){
                foreach(string link in links){
                    string backup=Path.Combine(stage,Path.GetFileName(link));
                    if(File.Exists(backup))File.Copy(backup,link,true);
                    else File.Delete(link);
                }
            }
            keepStage=false;
            throw;
        } finally {
            if(!keepStage){
            foreach(string link in links)File.Delete(Path.Combine(stage,Path.GetFileName(link)));
            foreach(string file in files) {
                File.Delete(Path.Combine(stage,file));
                File.Delete(Path.Combine(stage,file+".old"));
            }
            Directory.Delete(stage);
            }
        }
    }
    static void Uninstall() {
        CloseTools();
        Links(true,false);
        foreach(string file in files) File.Delete(Path.Combine(directory,file));
        if(Directory.Exists(directory) && Directory.GetFileSystemEntries(directory).Length==0) Directory.Delete(directory);
    }
    static bool Ask(string text) {
        return MessageBox.Show(text,"Codex Switcher 2.0.1",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;
    }
    [STAThread] static int Main(string[] args) {
        Application.EnableVisualStyles();
        testing=Array.IndexOf(args,"/test")>=0;
        try {
            if(testing) {
                string root=Path.Combine(Path.GetTempPath(),"Switcher test "+Guid.NewGuid().ToString("N"));
                directory=Path.Combine(root,"安装目录");
                programs=Directory.CreateDirectory(Path.Combine(root,"menu")).FullName;
                startup=Directory.CreateDirectory(Path.Combine(root,"startup")).FullName;
                Install(true);
                if(Directory.GetFiles(startup).Length!=1 || Directory.GetFiles(programs).Length!=3) return 2;
                Install(false);
                if(Directory.GetFiles(startup).Length!=0 || Directory.GetFiles(directory).Length!=3) return 3;
                Uninstall();
                Directory.Delete(programs);
                Directory.Delete(startup);
                Directory.Delete(root);
                return 0;
            }
            bool remove=Array.IndexOf(args,"/uninstall")>=0;
            string self=Assembly.GetExecutingAssembly().Location;
            if(remove && String.Equals(self,Path.Combine(directory,"Setup.exe"),StringComparison.OrdinalIgnoreCase)) {
                if(!Ask("卸载切换器和快捷方式？本地账号和备注将保留。"))return 0;
                string copy=Path.Combine(Path.GetTempPath(),"Switcher-"+Guid.NewGuid().ToString("N")+".exe");
                File.Copy(self,copy);
                Process.Start(copy,"/uninstall /wait "+Process.GetCurrentProcess().Id);
                return 0;
            }
            if(remove && args.Length==3 && args[1]=="/wait") {
                try{using(var parent=Process.GetProcessById(int.Parse(args[2])))parent.WaitForExit(5000);}
                catch(ArgumentException){}
            } else if(!Ask(remove?"卸载程序并保留账号数据？":"安装或更新 Codex Switcher？\n"+directory+"\n将关闭此目录中的旧版切换器。"))return 0;
            using(var mutex=new System.Threading.Mutex(false,@"Local\CodexSwitcherInstall")){
                if(!mutex.WaitOne(0))throw new IOException("已有安装任务正在运行。");
                if(remove){
                    Uninstall();
                    MessageBox.Show("已卸载。账号和备注仍保存在 %LOCALAPPDATA%\\CodexSwitcher。");
                }else{
                    bool auto=Ask("是否在登录 Windows 时启动侧栏按钮？\n选择否仍可从开始菜单手动启动。");
                    Install(auto);
                    if(auto)Process.Start(Path.Combine(directory,files[1]));
                    Process.Start(Path.Combine(directory,files[0]));
                }
            }
            return 0;
        }catch(Exception ex){
            if(!testing)MessageBox.Show(ex.Message,"操作未完成");
            return 1;
        }
    }
}

