using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Automation;

class Sidebar : Form {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd,int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get {var cp=base.CreateParams;cp.ExStyle|=0x08000080;return cp;}
    }
    IntPtr host;
    AutomationElement mode,activity;
    string target=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Switcher.exe");
    Timer timer=new Timer();
    void Launch(){
        try{
            foreach(var p in Process.GetProcessesByName("Switcher")){
                if(p.MainWindowHandle==IntPtr.Zero || p.MainModule.FileName!=target)continue;
                if(IsIconic(p.MainWindowHandle))ShowWindow(p.MainWindowHandle,9);
                SetForegroundWindow(p.MainWindowHandle);
                return;
            }
            Process.Start(target);
        }catch(Exception ex){MessageBox.Show(ex.Message);}
    }
    static AutomationElement Find(AutomationElement root,string name){
        return root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,name));
    }
    void Follow(){
        IntPtr h=GetForegroundWindow();
        if(h==IntPtr.Zero || IsIconic(h)){Hide();return;}
        if(h!=host || mode==null){
            Hide();
            int pid;
            GetWindowThreadProcessId(h,out pid);
            using(var p=Process.GetProcessById(pid)){
                if(p.ProcessName!="ChatGPT" || !p.MainModule.FileName.Contains(@"\OpenAI.Codex_"))return;
            }
            var root=AutomationElement.FromHandle(h);
            var anchor=Find(root,"切换模式，当前模式：Codex")??Find(root,"Switch mode, current mode: Codex");
            if(anchor==null)return;
            activity=Find(root,"活动视图")??Find(root,"搜索")??Find(root,"Activity view")??Find(root,"Search");
            if(activity==null)return;
            host=h;
            mode=anchor;
        }
        var left=mode.Current.BoundingRectangle;
        var right=activity.Current.BoundingRectangle;
        if(left.IsEmpty || right.IsEmpty || mode.Current.IsOffscreen || left.Height<16 ||
           Math.Abs(left.Y-right.Y)>left.Height/2 || right.Left-left.Right<left.Height*2.1){
            Hide();mode=null;return;
        }
        int width=(int)(left.Height*2.1);
        int height=(int)(left.Height*.81);
        var rect=new Rectangle((int)((left.Right+right.Left-width)/2),(int)(left.Y+(left.Height-height)/2),width,height);
        if(Bounds!=rect){
            Bounds=rect;
            if(Math.Abs(Font.Size-height*.46)>0.5){
                Font=new Font("Microsoft YaHei UI",(float)(height*.46),GraphicsUnit.Pixel);
                using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
                    path.AddArc(0,0,height,height,90,180);
                    path.AddArc(width-height,0,height,height,270,180);
                    path.CloseFigure();
                    Region=new Region(path);
                }
            }
        }
        if(GetForegroundWindow()==h && !Visible)Show();
    }
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr handle,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr handle,int id);
    protected override void WndProc(ref Message message){
        if(message.Msg==0x312 && message.WParam.ToInt32()==1){Launch();return;}
        base.WndProc(ref message);
    }
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        RegisterHotKey(Handle,1,0x4003,0x53);
    }
    protected override void OnHandleDestroyed(EventArgs e){
        UnregisterHotKey(Handle,1);
        base.OnHandleDestroyed(e);
    }
    public Sidebar(){
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;
        TopMost=true;
        Cursor=Cursors.Hand;
        BackColor=Color.FromArgb(35,75,66);
        ForeColor=Color.FromArgb(160,245,212);
        MouseEnter+=delegate{BackColor=Color.FromArgb(41,99,83);};
        MouseLeave+=delegate{BackColor=Color.FromArgb(35,75,66);};
        Paint+=(s,e)=>TextRenderer.DrawText(e.Graphics,"账号切换",Font,ClientRectangle,ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Launch();};
        ContextMenuStrip=new ContextMenuStrip();
        ContextMenuStrip.Items.Add("退出快捷按钮",null,delegate{Application.Exit();});
        timer.Tick+=delegate{
            try{Follow();}catch{mode=null;Hide();}
            timer.Interval=Visible?180:750;
        };
        var handle=Handle;
        timer.Start();
    }
    [STAThread] static void Main(){
        SetProcessDPIAware();
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\CodexSidebarQuickButton",out first)){
            if(!first)return;
            Application.EnableVisualStyles();
            using(var form=new Sidebar())Application.Run();
        }
    }
}

