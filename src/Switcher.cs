using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Threading.Tasks;

class Switcher : Form {
    static string vault = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexSwitcher");
    static string auth = Path.Combine(Environment.GetEnvironmentVariable("CODEX_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex"),"auth.json");
    static string ResolveCli(){
        foreach(var process in Clients()){
            try{
                string path=Path.Combine(Path.GetDirectoryName(process.MainModule.FileName),"resources","codex.exe");
                if(File.Exists(path))return path;
            }catch(InvalidOperationException){}
        }
        throw new FileNotFoundException("请先启动 Windows 商店版 ChatGPT 并打开 Codex。");
    }
    ListBox accounts = new ListBox();
    Label current = new Label(), quota = new Label();
    bool dark;
    static string Identity(byte[] data) {
        dynamic login = new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(data).TrimStart('\ufeff'));
        string token = login["tokens"]["id_token"];
        string payload = token.Split('.')[1].Replace('-','+').Replace('_','/');
        dynamic claims = new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(Convert.FromBase64String(payload.PadRight((payload.Length+3)/4*4,'='))));
        string email = claims["email"];
        string id = login["tokens"]["account_id"];
        if(String.IsNullOrWhiteSpace(email)||String.IsNullOrWhiteSpace(id)) throw new InvalidDataException();
        return email+" · "+id;
    }
    static string FileFor(string name) {
        using(var hash=SHA256.Create()) return Path.Combine(vault,BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(name)))+".bin");
    }
    static void WriteAtomic(string path, byte[] bytes) {
        string temp=path+"."+Guid.NewGuid();
        try {
            File.WriteAllBytes(temp,bytes);
            if(File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
        } finally {File.Delete(temp);}
    }
    static void Save(byte[] bytes) {
        WriteAtomic(FileFor(Identity(bytes)),ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
    }
    static byte[] Read(string file) {
        return ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
    }
    string active;
    Button themeButton, confirm, remove, saveButton;
    Color accent, muted, surface, track;
    Font heading=new Font("Microsoft YaHei UI",16,FontStyle.Bold);
    Font bold=new Font("Microsoft YaHei UI",11,FontStyle.Bold);
    Font small=new Font("Microsoft YaHei UI",9);
    Button ButtonAt(string title,int x,int y,int width,Action action) {
        var button=new Button{Text=title,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
        button.SetBounds(x,y,width,38);
        button.FlatAppearance.BorderSize=0;
        using(var path=Round(button.ClientRectangle,12))button.Region=new Region(path);
        button.Click+=delegate {try{action();} catch(Exception e){MessageBox.Show("操作未完成，请检查登录状态和文件权限。\n"+e.GetType().Name);}};
        Controls.Add(button);
        return button;
    }
    static System.Drawing.Drawing2D.GraphicsPath Round(Rectangle r,int radius){
        var p=new System.Drawing.Drawing2D.GraphicsPath();
        int d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
        p.AddArc(r.Left,r.Top,d,d,180,90);
        p.AddArc(r.Right-d,r.Top,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
        p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
        p.CloseFigure();
        return p;
    }
    static void Box(Graphics g,Color color,int x,int y,int w,int h,int radius){
        if(w<1)return;
        using(var path=Round(new Rectangle(x,y,w,h),radius))
        using(var brush=new SolidBrush(color))g.FillPath(brush,path);
    }
    void Caption(Graphics g,string text,Font font,Color color,int x,int y,int w,int h,bool center=false){
        TextRenderer.DrawText(g,text,font,new Rectangle(x,y,w,h),color,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
    }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int size);
    void Theme(){
        int night=dark?1:0;
        DwmSetWindowAttribute(Handle,20,ref night,4);
        BackColor=dark?Color.FromArgb(24,27,30):Color.FromArgb(246,248,249);
        ForeColor=dark?Color.WhiteSmoke:Color.FromArgb(24,36,44);
        accent=dark?Color.FromArgb(125,228,193):Color.FromArgb(0,118,91);
        muted=dark?Color.FromArgb(173,184,188):Color.FromArgb(85,100,112);
        surface=dark?Color.FromArgb(36,41,45):Color.White;
        track=dark?Color.FromArgb(66,75,78):Color.FromArgb(215,225,228);
        accounts.BackColor=BackColor;
        themeButton.Text=dark?"浅色":"深色";
        foreach(Button b in Controls.OfType<Button>()){
            b.BackColor=surface;
            b.ForeColor=ForeColor;
        }
        UpdateSelection();
        Invalidate(true);
    }
    void UpdateSelection(){
        string item=accounts.SelectedItem as string;
        remove.Enabled=item!=null;
        confirm.Enabled=item!=null && item!=active && !item.StartsWith("无法读取 · ");
        confirm.BackColor=confirm.Enabled?accent:track;
        confirm.ForeColor=BackColor;
        saveButton.Text=active!=null && accounts.Items.Contains(active)?"重新保存":"保存当前";
        saveButton.Enabled=active!=null;
        Invalidate();
    }
    void Reload(){
        string selected=accounts.SelectedItem as string;
        active=null;
        try{active=Identity(File.ReadAllBytes(auth));}catch{}
        current.Text=active==null?"请先登录 ChatGPT":"当前  "+active.Split(' ')[0];
        accounts.Items.Clear();
        foreach(string file in Directory.GetFiles(vault,"*.bin")){
            try{accounts.Items.Add(Identity(Read(file)));}catch{accounts.Items.Add("无法读取 · "+Path.GetFileName(file));}
        }
        if(selected!=null && accounts.Items.Contains(selected))accounts.SelectedItem=selected;
        accounts.Visible=accounts.Items.Count>0;
        UpdateSelection();
    }
    void DrawAccount(object sender,DrawItemEventArgs e){
        if(e.Index<0)return;
        var g=e.Graphics;
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        bool selected=(e.State&DrawItemState.Selected)!=0;
        int y=e.Bounds.Y,w=Math.Min(accounts.ClientSize.Width,e.Bounds.Width)-2;
        string item=accounts.Items[e.Index].ToString();
        using(var brush=new SolidBrush(BackColor))g.FillRectangle(brush,e.Bounds);
        Box(g,selected?(dark?Color.FromArgb(34,65,60):Color.FromArgb(216,244,235)):surface,0,y+3,w,58,13);
        Box(g,selected?accent:track,17,y+22,20,20,10);
        if(selected)Caption(g,"✓",bold,BackColor,14,y+17,26,30,true);
        else Box(g,surface,19,y+24,16,16,8);
        Caption(g,Display(item),bold,ForeColor,51,y+6,208,28);
        Caption(g,"ID  ··· "+item.Substring(Math.Max(0,item.Length-8)),small,muted,52,y+30,208,23);
        MiniBars(g,item,y);
        Caption(g,item==active?"当前使用":selected?"已选中":"",Font,accent,w-112,y,100,64,true);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        var g=e.Graphics;
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        Caption(g,"Codex  /  账号切换",heading,ForeColor,24,15,370,44);
        Box(g,surface,24,76,592,166,18);
        Box(g,accent,44,95,46,46,23);
        string email=active==null?"请先登录 ChatGPT":Display(active);
        Caption(g,active==null?"?":email.Substring(0,1).ToUpper(),heading,BackColor,44,95,46,46,true);
        Caption(g,"当前账号",small,muted,102,92,200,23);
        Caption(g,active==null?email:Display(active),bold,ForeColor,102,113,378,31);
        var matches=System.Text.RegularExpressions.Regex.Matches(quota.Text,@"(5 小时|每周|\d+ 分钟) 剩余 (\d+)%(?: (\d+/\d+ \d+:\d+))?");
        if(matches.Count==0)Caption(g,quota.Text,Font,muted,44,160,535,54);
        for(int i=0;i<matches.Count && i<2;i++){
            int x=44+i*286;
            int value=Math.Min(100,int.Parse(matches[i].Groups[2].Value));
            Color tint=value<=10?(dark?Color.LightCoral:Color.Firebrick):value<=25?(dark?Color.SandyBrown:Color.DarkGoldenrod):accent;
            Caption(g,matches[i].Groups[1].Value+"剩余",Font,muted,x,161,170,28);
            Caption(g,value+"%",bold,tint,x+192,161,68,28,true);
            if(matches[i].Groups[3].Success)Caption(g,matches[i].Groups[3].Value+" 重置",small,muted,x,211,252,24);
            Box(g,track,x,201,260,8,4);
            Box(g,tint,x,201,260*value/100,8,4);
        }
        Caption(g,"已保存账号   "+accounts.Items.Count,bold,ForeColor,24,260,260,38);
        if(accounts.Items.Count==0){
            Box(g,surface,24,312,592,182,16);
            Caption(g,"还没有保存的账号",bold,ForeColor,24,366,592,36,true);
            Caption(g,"保存当前账号，或添加其他账号",Font,muted,24,403,592,30,true);
        }
        Box(g,track,24,522,592,1,1);
        Caption(g,"切换会重启客户端，请先保存工作。",small,muted,24,540,405,38);
    }
    static string WindowText(dynamic window){
        if(window==null)return "—";
        int minutes=window["windowDurationMins"];
        string reset="";
        if(window.ContainsKey("resetsAt") && window["resetsAt"]!=null){
            var time=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Convert.ToDouble(window["resetsAt"])).ToLocalTime();
            reset=" "+time.ToString("MM/dd HH:mm");
        }
        return (minutes==300?"5 小时":minutes==10080?"每周":minutes+" 分钟")+" 剩余 "+(100-(int)window["usedPercent"])+"%"+reset;
    }
    bool loading,closeAfterRefresh;
    bool privacy=true;
    string Display(string id){
        if(id==null)return "未登录";
        string path=FileFor(id)+".alias";
        if(File.Exists(path))return File.ReadAllText(path);
        string email=id.Split(' ')[0];
        int at=email.IndexOf('@');
        return privacy && at>0?email.Substring(0,Math.Min(2,at))+"***"+email.Substring(at):email;
    }
    void RenameAccount(){
        string id=accounts.SelectedItem as string ?? active;
        if(id==null)return;
        string path=FileFor(id)+".alias";
        using(var dialog=new Form{Text="账号备注 · 留空恢复邮箱",ClientSize=new Size(340,112),StartPosition=FormStartPosition.CenterParent,BackColor=BackColor,Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false}){
            var input=new TextBox{Left=16,Top=17,Width=308,MaxLength=24,Text=File.Exists(path)?File.ReadAllText(path):""};
            var ok=new Button{Text="保存",Left=224,Top=60,Width=100,Height=34,DialogResult=DialogResult.OK};
            dialog.Controls.AddRange(new Control[]{input,ok});
            dialog.AcceptButton=ok;
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            if(input.Text.Trim()=="")File.Delete(path);
            else WriteAtomic(path,Encoding.UTF8.GetBytes(input.Text.Trim()));
            Invalidate(true);
        }
    }
    System.Collections.Generic.Dictionary<string,string> rates=new System.Collections.Generic.Dictionary<string,string>();
    void MiniBars(Graphics g,string id,int y){
        string text;
        if(!rates.TryGetValue(id,out text))text="等待读取";
        var matches=System.Text.RegularExpressions.Regex.Matches(text,@"(5 小时|每周|\d+ 分钟) 剩余 (\d+)%");
        if(matches.Count==0){Caption(g,text,small,muted,276,y,200,64);return;}
        for(int i=0;i<matches.Count && i<2;i++){
            int value=Math.Min(100,int.Parse(matches[i].Groups[2].Value));
            int top=y+10+i*22;
            Color tint=value<=10?Color.IndianRed:value<=25?Color.DarkOrange:accent;
            Caption(g,matches[i].Groups[1].Value,small,muted,272,top,62,22);
            Box(g,track,336,top+9,88,5,2);
            Box(g,tint,336,top+9,88*value/100,5,2);
            Caption(g,value+"%",small,tint,428,top,50,22,true);
        }
    }
    static string ReadOther(string id){
        string dir=Path.Combine(vault,Guid.NewGuid().ToString("N"));
        string file=Path.Combine(dir,"auth.json");
        try{
            Directory.CreateDirectory(dir);
            byte[] original=Read(FileFor(id));
            if(Identity(original)!=id)return "登录信息异常";
            WriteAtomic(file,original);
            try{return Query(dir);}
            finally{
                byte[] updated=File.ReadAllBytes(file);
                if(!updated.SequenceEqual(original) && Identity(updated)==id && File.Exists(FileFor(id)) && Read(FileFor(id)).SequenceEqual(original))Save(updated);
            }
        }catch(FileNotFoundException){return "请打开 Codex 后刷新";}catch{return "额度不可用";}
        finally{
            try{
                if(Path.GetDirectoryName(Path.GetFullPath(dir))==Path.GetFullPath(vault) && Directory.Exists(dir))Directory.Delete(dir,true);
            }catch{}
        }
    }
    async void RefreshQuota(){
        if(loading || switching || !Enabled)return;
        loading=true;
        quota.Text="正在读取当前额度…";
        try{
            string id=active;
            string result=await Task.Run(()=>Query(null));
            if(id!=active)return;
            quota.Text=result;
            if(id!=null)rates[id]=result;
            accounts.Invalidate();
            foreach(string other in accounts.Items.Cast<string>().ToArray()){
                if(switching || closeAfterRefresh)break;
                if(other==id || !File.Exists(FileFor(other)))continue;
                rates[other]=await Task.Run(()=>ReadOther(other));
                accounts.Invalidate();
            }
        }catch{quota.Text="额度暂不可用，请刷新重试";}
        finally{loading=false;if(closeAfterRefresh)Close();}
    }

    static string Query(string dir){
        try{
            var start=new ProcessStartInfo(ResolveCli(),"app-server"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
            };
            if(dir!=null){start.EnvironmentVariables["CODEX_HOME"]=dir;start.WorkingDirectory=dir;}
            using(var p=Process.Start(start)){

                    p.BeginErrorReadLine();
                    try{
                        p.StandardInput.WriteLine("{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"switcher\",\"version\":\"1.0\"}}}");
                        var timer=Stopwatch.StartNew();
                        while(timer.ElapsedMilliseconds<15000){
                            var line=p.StandardOutput.ReadLineAsync();
                            if(!line.Wait(15000)||line.Result==null)break;
                            dynamic response=new JavaScriptSerializer().DeserializeObject(line.Result);
                            if(!response.ContainsKey("id"))continue;
                            if(response["id"]==1){
                                p.StandardInput.WriteLine("{\"method\":\"initialized\"}");
                                p.StandardInput.WriteLine("{\"id\":2,\"method\":\"account/rateLimits/read\"}");
                            }else if(response["id"]==2){
                                dynamic rate=response["result"]["rateLimits"];
                                return (string)(WindowText(rate["primary"])+"      "+WindowText(rate["secondary"]));
                            }
                        }
                        return "额度读取超时";
                    }finally{if(!p.HasExited)p.Kill();}
                }
        }catch(FileNotFoundException){return "请打开 Codex 后刷新";}catch{return "额度不可用";}
    }
    async void AddAccount(){
        string folder=Path.Combine(vault,Guid.NewGuid().ToString());
        try{
            Directory.CreateDirectory(folder);
            var start=new ProcessStartInfo(ResolveCli(),"login -c cli_auth_credentials_store=\\\"file\\\""){UseShellExecute=false};
            start.EnvironmentVariables["CODEX_HOME"]=folder;start.WorkingDirectory=folder;
            Enabled=false; using(var login=Process.Start(start)){
                await Task.Run(()=>login.WaitForExit());
                if(login.ExitCode!=0)throw new InvalidOperationException();
                byte[] bytes=File.ReadAllBytes(Path.Combine(folder,"auth.json"));
                if(File.Exists(auth) && Identity(bytes)==Identity(File.ReadAllBytes(auth))){
                    MessageBox.Show("登录的是当前账号，请在浏览器选择另一个账号。");return;
                }
                Save(bytes);
                Reload();
            }
        }catch(FileNotFoundException){MessageBox.Show("请先启动 Windows 商店版 ChatGPT 并打开 Codex，然后重新添加。");}catch{MessageBox.Show("添加未完成，请检查浏览器登录结果。");}
        finally{
            Enabled=true; RefreshQuota(); try{if(Path.GetDirectoryName(Path.GetFullPath(folder))==Path.GetFullPath(vault) && Directory.Exists(folder)) Directory.Delete(folder,true);}catch{MessageBox.Show("请清理临时登录目录 "+folder);}
        }
    }
    static bool IsClient(Process p){
        try{
            string path=p.MainModule.FileName;
            return path.StartsWith(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"WindowsApps\OpenAI.Codex_"),StringComparison.OrdinalIgnoreCase)
                && path.EndsWith(@"__2p2nqsd0c76g0\app\ChatGPT.exe",StringComparison.OrdinalIgnoreCase);
        }catch(InvalidOperationException){return false;}
    }
    static Process[] Clients(){
        return Process.GetProcessesByName("ChatGPT").Where(IsClient).ToArray();
    }
    static bool WaitUntil(Func<bool> ready,int milliseconds){
        var clock=Stopwatch.StartNew();
        do{
            if(ready())return true;
            System.Threading.Thread.Sleep(200);
        }while(clock.ElapsedMilliseconds<milliseconds);
        return ready();
    }
    static void CloseDesktop(){
        foreach(var client in Clients()){
            try{if(client.MainWindowHandle!=IntPtr.Zero)client.CloseMainWindow();}
            catch(InvalidOperationException){}
        }
        if(WaitUntil(()=>Clients().Length==0,5000))return;
        foreach(var client in Clients()){
            try{if(!client.HasExited && IsClient(client))client.Kill();}
            catch(InvalidOperationException){}
        }
        if(!WaitUntil(()=>Clients().Length==0,6000))throw new IOException("客户端未完全退出，已停止换号。");
    }
    static bool StartDesktop(){
        Process.Start("explorer.exe",@"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App");
        return WaitUntil(()=>Clients().Any(p=>p.MainWindowHandle!=IntPtr.Zero),30000);
    }
    static void ChangeAccount(string old,string name,byte[] target){
        byte[] previous=File.ReadAllBytes(auth);
        if(Identity(previous)!=old)throw new IOException("登录状态已变化，请刷新。");
        Save(previous);
        CloseDesktop();
        bool replaced=false;
        try{
            previous=File.ReadAllBytes(auth);
            if(Identity(previous)!=old || Clients().Length!=0)throw new IOException("登录状态已变化，请刷新。");
            Save(previous);
            WriteAtomic(auth,target);
            replaced=true;
            if(!StartDesktop())throw new IOException("客户端启动超时。");
            System.Threading.Thread.Sleep(1500);
            if(Identity(File.ReadAllBytes(auth))!=name || Clients().Length==0)
                throw new IOException("登录状态核对失败。");
        }catch(Exception error){
            if(replaced){
                if(File.Exists(auth) && Identity(File.ReadAllBytes(auth))!=name)
                    throw new IOException("检测到其他登录状态，已停止自动覆盖，请检查客户端。");
                CloseDesktop();
                WriteAtomic(auth,previous);
            }
            if(Clients().Length==0 && !StartDesktop())throw new IOException("请手动打开 ChatGPT 检查登录状态。");
            throw new IOException(error.Message+(replaced?" 已恢复原登录文件。":""));
        }
    }
    bool switching;
    async void Switch(){
        string name=accounts.SelectedItem as string;
        if(name==null || switching)return;
        try{
            if(MessageBox.Show("切换至 "+Display(name)+"？\n请保存工作。将自动关闭 ChatGPT / Codex，必要时结束后台进程，正在运行的任务会中断。","切换并重启",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
            switching=true;
            Enabled=false;
            confirm.Text="正在切换…";
            while(loading)await Task.Delay(100);
            confirm.Text="验证账号…";
            string status=await Task.Run(()=>ReadOther(name));
            if(!status.Contains("%"))throw new IOException("无法验证目标账号，请检查网络或重新添加该账号。");
            confirm.Text="正在重启…";
            var target=Read(FileFor(name));
            if(Identity(target)!=name)throw new InvalidDataException();
            string old=Identity(File.ReadAllBytes(auth));
            if(old!=active || old==name)throw new IOException("账号状态已变化，请刷新。");
            await Task.Run(()=>ChangeAccount(old,name,target));
        }catch(Exception ex){MessageBox.Show("切换未完成。"+ex.Message);}
        finally{
            if(switching){
                switching=false;
                Enabled=true;
                confirm.Text="确定切换";
                Reload();
                RefreshQuota();
            }
        }
    }

    public Switcher(){
        Directory.CreateDirectory(vault);
        Font=new Font("Microsoft YaHei UI",10);
        Text="Codex  ·  账号切换";
        AutoScaleMode=AutoScaleMode.None;
        DoubleBuffered=true;
        ClientSize=new Size(640,600);
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        accounts.SetBounds(24,306,592,192);
        accounts.BorderStyle=BorderStyle.None;
        accounts.IntegralHeight=false;
        accounts.DrawMode=DrawMode.OwnerDrawFixed;
        accounts.ItemHeight=64;
        accounts.DrawItem+=DrawAccount;
        accounts.Cursor=Cursors.Hand;
        Controls.Add(accounts);
        themeButton=ButtonAt("浅色",536,18,80,()=>{dark=!dark;Theme();});
        ButtonAt("备注",322,260,78,RenameAccount);
        ButtonAt("隐私",360,18,80,()=>{privacy=!privacy;Invalidate(true);});
        ButtonAt("刷新",448,18,80,()=>{Reload();RefreshQuota();});
        ButtonAt("＋ 添加账号",498,260,118,AddAccount);
        saveButton=ButtonAt("保存当前",490,99,106,()=>{Save(File.ReadAllBytes(auth));Reload();RefreshQuota();});
        remove=ButtonAt("移除",410,260,78,()=>{
            string name=accounts.SelectedItem as string;
            if(name!=null && MessageBox.Show("移除本机保存的 "+Display(name)+"？","移除记录",MessageBoxButtons.YesNo)==DialogResult.Yes){
                File.Delete(name.StartsWith("无法读取 · ")?Path.Combine(vault,name.Substring("无法读取 · ".Length)):FileFor(name));File.Delete(FileFor(name)+".alias");Reload();
            }
        });
        confirm=ButtonAt("确定切换",464,540,152,Switch);
        confirm.Font=bold;
        accounts.SelectedIndexChanged+=delegate{UpdateSelection();};
        quota.TextChanged+=delegate{Invalidate();};
        dark=true;
        Theme();Reload();
        FormClosing+=(s,e)=>{if(switching || !Enabled)e.Cancel=true;else if(loading){e.Cancel=true;Hide();closeAfterRefresh=true;}};
        Shown+=delegate{RefreshQuota();};
        var timer=new Timer{Interval=180000};
        timer.Tick+=delegate{RefreshQuota();};timer.Start();
    }
    [STAThread] static void Main(string[] args){
        using(var mutex=new System.Threading.Mutex(false,args.Contains("--test") ? @"Local\CodexSwitcherSmoke" : @"Local\CodexSwitcherLocal")){
            try{if(!mutex.WaitOne(0)){MessageBox.Show("账号管理器已打开，请在任务栏选择窗口。");return;}}catch(System.Threading.AbandonedMutexException){}
            if(args.Contains("--test")){
                vault=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
                Directory.CreateDirectory(vault);
                auth=Path.Combine(vault,"mock.json");
                var mock=Encoding.UTF8.GetBytes("{\"tokens\":{\"account_id\":\"test\",\"id_token\":\"x.eyJlbWFpbCI6InRlc3QifQ.x\"}}");
                Save(mock);
                Save(mock);
                WriteAtomic(auth,mock);
                WriteAtomic(auth,Read(FileFor("test · test")));
                Environment.ExitCode=File.ReadAllBytes(auth).SequenceEqual(mock)?0:1;
                File.Delete(auth);
                File.Delete(FileFor("test · test"));
                Directory.Delete(vault);
                return;
            }
            Application.EnableVisualStyles();
            using(var app=new Switcher()){
                if(args.Contains("--check")){
                    app.Shown+=async delegate{while(app.loading)await Task.Delay(100);Environment.ExitCode=(app.quota.Text.Contains("%")?0:1)+(app.current.Text.StartsWith("当前")?0:2);app.Close();};
                }
                Application.Run(app);
            }
        }
    }
}




