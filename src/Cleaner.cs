using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class Cleaner {
    internal const string Duplicate="중복 복사본", Temp="임시 파일", Cache="캐시", Dump="오류 덤프",
        Partial="미완료 다운로드", Logs="로그", Recent="최근 문서 바로가기";
    internal static readonly string[] Labels={Temp,Cache,Dump,Partial,Duplicate,Logs,Recent};
    internal static readonly string[] Rules={"7일 이상","14일 이상","30일 이상","30일 이상","내용 일치","30일 이상","30일 이상 · 원본 유지"};
    static readonly string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string recent=Environment.GetFolderPath(Environment.SpecialFolder.Recent);
    static readonly string temp=Path.Combine(local,"Temp");
    static readonly string dumps=Path.Combine(local,"CrashDumps");
    static readonly string[] browsers={Path.Combine(local,@"Microsoft\Edge\User Data"),Path.Combine(local,@"Google\Chrome\User Data")};
    static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    static bool Below(string path,string root){return Same(path,root)||path.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase);}
    static bool BrowserFolder(string path){
        foreach(var root in browsers){
            if(path.Length<=root.Length||!Below(path,root))continue;
            var parts=path.Substring(root.Length+1).Split('\\');
            if(parts.Length==3&&Regex.IsMatch(parts[0],@"^(Default|Profile [0-9]+)$")&&Same(parts[1],"Cache")&&Same(parts[2],"Cache_Data"))return true;
        }
        return false;
    }
    internal static bool Special(string path){
        if(String.IsNullOrEmpty(path))return false;
        return Same(path,dumps)||Same(path,recent)||BrowserFolder(path)||
            (Below(path,temp)&&!path.Substring(temp.Length).Split('\\').Any(p=>p.StartsWith(".")||p.StartsWith("FileFlow-",StringComparison.OrdinalIgnoreCase)));
    }
    internal static bool ValidParent(string path){return Meter.Safe(path)||Special(path);}
    internal static bool Closed(string path){
        if(!BrowserFolder(path))return true;
        var processes=Process.GetProcessesByName(Below(path,browsers[0])?"msedge":"chrome");
        foreach(var proc in processes)proc.Dispose();
        return processes.Length==0;
    }
    internal static List<string> Locations(){
        var result=new List<string>{temp,dumps,recent,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")};
        foreach(var root in browsers){
            try{
                if(!Directory.Exists(root))continue;
                Flow.Check(root);
                foreach(var profile in Directory.EnumerateDirectories(root)){
                    var path=Path.Combine(profile,"Cache","Cache_Data");
                    if(BrowserFolder(path))result.Add(path);
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return result.Where(x=>!String.IsNullOrWhiteSpace(x)&&Directory.Exists(x)).ToList();
    }
    internal static string Kind(FileInfo f){
        if((f.Attributes&(FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.ReadOnly|FileAttributes.Offline|FileAttributes.Hidden))!=0)return null;
        double days=(DateTime.UtcNow-f.LastWriteTimeUtc).TotalDays;
        if(days<7)return null;
        var ext=f.Extension.ToLowerInvariant();
        if(ext==".lnk")return days>=30&&Same(f.DirectoryName,recent)?Recent:null;
        if(ext.Length==0 && BrowserFolder(f.DirectoryName))return days>=14&&Regex.IsMatch(f.Name,@"^[a-fA-F0-9]{16}_[01]$")?Cache:null;
        switch(ext){
            case ".tmp":case ".temp":return Temp;
            case ".cache":return days>=14?Cache:null;
            case ".dmp":case ".mdmp":return days>=30?Dump:null;
            case ".crdownload":case ".part":return days>=30?Partial:null;
            case ".log":return days>=30?Logs:null;
        }
        return null;
    }
    internal static string Group(string path){
        var regular=Flow.Category(path);
        if(regular!=null)return regular;
        switch(Path.GetExtension(path).ToLowerInvariant()){
            case ".tmp":case ".temp":return Temp;
            case ".cache":return Cache;
            case ".dmp":case ".mdmp":return Dump;
            case ".part":case ".crdownload":return Partial;
            case ".log":return Logs;
            case ".lnk":return Recent;
        }
        return Regex.IsMatch(Path.GetFileName(path),@"^[a-fA-F0-9]{16}_[01]$")?Cache:null;
    }
}
partial class Desk {
    void ConfigurePin(ContextMenuStrip menu){
        string path=Environment.GetCommandLineArgs().Contains("--preview")?Path.Combine(Environment.CurrentDirectory,"test-"+Guid.NewGuid()+".opt"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ylabs-FileFlow-pin.opt");
        var pin=new ToolStripMenuItem("항상 위  ·  우선 모드"){CheckOnClick=true,Checked=File.Exists(path)};
        TopMost=buddy.TopMost=pin.Checked;
        pin.CheckedChanged+=delegate{
            TopMost=pin.Checked;buddy.TopMost=pin.Checked;
            try{if(pin.Checked)File.WriteAllText(path,"1");else if(File.Exists(path))File.Delete(path);}
            catch(Exception){Notify("현재 창에 적용했지만 설정을 저장하지 못했어.");}
        };
        menu.Items.Add(pin);
    }
    Task<bool> ChooseClean(CleanPlan plan){
        var tcs=new TaskCompletionSource<bool>();
        var options=new Dictionary<string,CheckBox>();
        Action<bool> finish=ok=>{
            if(ok)plan.Items.RemoveAll(c=>!options[c.Kind].Checked);
            EndSheet();tcs.TrySetResult(ok);
        };
        var p=BeginSheet("PC 클리너    /    정리 항목",()=>finish(false));
        var summary=new SingleLineLabel{Left=105,Top=p.Height-38,Height=32,Width=p.Width-272,ForeColor=light};
        p.Controls.Add(summary);
        var next=SheetButton("파일 확인",p.Width-137,p.Height-38,135,5,()=>finish(true));
        var totals=plan.Items.GroupBy(c=>c.Kind).ToDictionary(g=>g.Key,g=>new {Count=g.Count(),Bytes=g.Sum(x=>x.Bytes)});
        Action update=delegate{
            int n=0;long total=0;
            foreach(var pair in options)if(pair.Value.Checked){n+=totals[pair.Key].Count;total+=totals[pair.Key].Bytes;}
            summary.Text=n.ToString("N0")+"개 선택    /    "+FileSize(total);
            next.Enabled=n>0;
        };
        SheetButton("전체 선택",0,p.Height-38,96,0,delegate{
            bool on=options.Values.Any(c=>c.Enabled&&!c.Checked);
            foreach(var c in options.Values)c.Checked=on&&c.Enabled;
        });
        for(int i=0;i<Cleaner.Labels.Length;i++){
            string kind=Cleaner.Labels[i];
            bool has=totals.ContainsKey(kind);
            int y=35+i*26;
            var c=new CheckBox{Text=kind,Bounds=new Rectangle(6,y,159,25),Enabled=has,Checked=has&&i<5,ForeColor=light,BackColor=BackColor};
            options.Add(kind,c);p.Controls.Add(c);
            var rule=new Label{Text=Cleaner.Rules[i],Left=170,Top=y,Height=25,Width=159,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Color.Silver};
            var value=new Label{Text=has?totals[kind].Count.ToString("N0")+"개    "+FileSize(totals[kind].Bytes):"—",Left=p.Width-202,Top=y,Height=25,Width=194,TextAlign=ContentAlignment.MiddleRight,ForeColor=has?mint:Color.Gray};
            c.BackColor=rule.BackColor=value.BackColor=RowShade(i);
            p.Controls.Add(rule);p.Controls.Add(value);
            c.CheckedChanged+=delegate{update();};
        }
        p.Paint+=delegate(object sender,PaintEventArgs e){
            using(var pen=new Pen(ruleColor)){
                for(int i=0;i<Cleaner.Labels.Length;i++){
                    int y=35+i*26;
                    using(var bg=new SolidBrush(RowShade(i)))e.Graphics.FillRectangle(bg,0,y,p.Width,25);
                    e.Graphics.DrawLine(pen,0,y+25,p.Width,y+25);
                    e.Graphics.DrawLine(pen,165,y+5,165,y+19);
                    e.Graphics.DrawLine(pen,p.Width-204,y+5,p.Width-204,y+19);
                }
            }
        };
        p.Resize+=delegate{
            p.Invalidate();
            foreach(Control c in p.Controls){
                if(c is CheckBox)c.Width=159;
                if(c is Label&&!(c is SingleLineLabel)){
                    var l=(Label)c;
                    if(l.TextAlign==ContentAlignment.MiddleRight){l.Left=p.Width-202;l.Width=194;}
                    else l.Width=159;
                }
            }
        };
        update();return tcs.Task;
    }
}
