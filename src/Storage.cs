using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;

class Usage {
    public string Path;
    public long Count,Bytes,Here,LocalBytes,Candidates;
    public Usage Parent;
}
class Meter {
    public long Seen,Ignored;
    public static bool Candidate(FileInfo f){
        return (f.Attributes&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline))==0 &&
            !f.Name.StartsWith(".")&&!f.Name.StartsWith("~")&&Flow.Category(f.Name)!=null;
    }
    public static Usage Recommend(IEnumerable<Usage> folders){
        return folders.Where(x=>x.Candidates>0 && Safe(x.Path)).OrderByDescending(x=>x.Candidates).ThenByDescending(x=>x.LocalBytes).FirstOrDefault();
    }
    public static Usage HomePick(){
        var choices=new List<Usage>();
        foreach(var p in new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)}){
            try{
                if(String.IsNullOrEmpty(p)||!Directory.Exists(p)||(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)continue;
                var n=new Usage{Path=p};
                foreach(var file in new DirectoryInfo(p).EnumerateFiles().Take(1000))if(Candidate(file))n.Candidates++;
                choices.Add(n);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return Recommend(choices);
    }
    public List<Usage> Read(string root,CancellationToken cancel){
        var all=new List<Usage>();
        var todo=new Stack<Usage>();
        todo.Push(new Usage{Path=root});
        while(todo.Count>0){
            cancel.ThrowIfCancellationRequested();
            var node=todo.Pop();all.Add(node);
            try{
                var folder=new DirectoryInfo(node.Path);
                if((folder.Attributes&FileAttributes.ReparsePoint)!=0){Ignored++;continue;}
                foreach(var f in folder.EnumerateFileSystemInfos()){
                    cancel.ThrowIfCancellationRequested();
                    try{
                        var flags=f.Attributes;
                        if((flags&(FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline))!=0){Ignored++;continue;}
                        if(f is DirectoryInfo)todo.Push(new Usage{Path=f.FullName,Parent=node});
                        else{if(Candidate((FileInfo)f))node.Candidates++;node.LocalBytes+=((FileInfo)f).Length;node.Here++;Interlocked.Increment(ref Seen);}
                    }catch(IOException){Ignored++;}catch(UnauthorizedAccessException){Ignored++;}
                }
            }catch(IOException){Ignored++;}catch(UnauthorizedAccessException){Ignored++;}
        }
        for(int i=all.Count-1;i>=0;i--){
            var n=all[i];n.Count+=n.Here;n.Bytes+=n.LocalBytes;
            if(n.Parent!=null){n.Parent.Count+=n.Count;n.Parent.Bytes+=n.Bytes;}
        }
        return all;
    }
    public static string SizeOf(long bytes){
        double n=bytes;int i=0;while(n>=1024 && i<4){n/=1024;i++;}
        return n.ToString("N1")+" "+new[]{"B","KB","MB","GB","TB"}[i];
    }
    public static bool IsRoot(string p){
        var full=Path.GetFullPath(p);
        return String.Equals(full,Path.GetPathRoot(full),StringComparison.OrdinalIgnoreCase);
    }
    public static bool Safe(string p){
        string root=Path.GetPathRoot(p);
        if(p==root)return false;
        foreach(var part in p.Substring(root.Length).Split('\\'))
            if(part.StartsWith(".")||part.StartsWith("$")||part.StartsWith("FileFlow-")||
                new[]{"Windows","Program Files","Program Files (x86)","ProgramData","AppData","Recovery","WindowsApps","System Volume Information"}.Contains(part,StringComparer.OrdinalIgnoreCase))return false;
        return true;
    }
}
class DriveRow {
    public string Root;
    public long Free,Total;
    public override string ToString(){return Root+"   "+Meter.SizeOf(Free)+" 여유 / "+Meter.SizeOf(Total);}
}
class Storage:UserControl{
    ActionKey diskKey=new ActionKey(),sortKey=new ActionKey();
    public Action<ContextMenuStrip,string> ChooseMenu;
    void Options(ComboBox box,string caption){
        if(Running)return;
        var options=new ContextMenuStrip();
        for(int i=0;i<box.Items.Count;i++){
            int index=i;
            var option=new ToolStripMenuItem(box.Items[i].ToString()){Checked=i==box.SelectedIndex,Tag=box.Items[i] as DriveRow};
            option.Click+=delegate{box.SelectedIndex=index;};
            options.Items.Add(option);
        }
        ChooseMenu(options,caption);
    }
    ComboBox drive=new ComboBox(),sort=new ComboBox();
    ListView list=new ListView();
    Label status=new Label();
    Button scan=new ActionKey{style=2},choose=new ActionKey{style=1};
    TextBox filter=new TextBox();
    CancellationTokenSource token;
    List<Usage> data=new List<Usage>();
    readonly List<string> roots=new List<string>();
    public event Action<string> LeaveMap;
    public event Action<bool> Activity;
    public event Action<string> Status;
    public string CurrentPath {get{return list.SelectedItems.Count==1?(string)list.SelectedItems[0].Tag:drive.SelectedIndex<0?null:roots[drive.SelectedIndex];}}
    public bool Running {get{return token!=null;}}
    bool leaveAfterStop;
    Button back=new ActionKey{Text="←  돌아가기"};
    Label find=new Label{Text="검색",TextAlign=ContentAlignment.MiddleCenter};
    public Usage BestFolder(){
        return Meter.Recommend(data.Where(n=>n.Parent!=null && n.Path.IndexOf(filter.Text,StringComparison.OrdinalIgnoreCase)>=0));
    }
    public void Cancel(){if(token!=null)token.Cancel();}
    public void Back(){
        if(Running){leaveAfterStop=true;Cancel();}
        else LeaveMap(null);
    }
    public void Open(string root){
        if(Running)return;
        string old=drive.SelectedIndex<0?null:roots[drive.SelectedIndex];
        refreshing=true;
        roots.Clear();drive.Items.Clear();
        foreach(var d in DriveInfo.GetDrives()){
            try{
                if((d.DriveType==DriveType.Fixed || d.DriveType==DriveType.Removable) && d.IsReady){
                    drive.Items.Add(new DriveRow{Root=d.Name,Free=d.AvailableFreeSpace,Total=d.TotalSize});
                    roots.Add(d.Name);
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        int initial=roots.FindIndex(p=>String.Equals(p,root??old,StringComparison.OrdinalIgnoreCase));
        if(roots.Count>0)drive.SelectedIndex=Math.Max(0,initial);
        refreshing=false;
        if(old!=null && initial<0)ResetResults();
        scan.Enabled=drive.SelectedIndex>=0;
        if(root!=null && initial>=0)Start(this,EventArgs.Empty);
        else if(root!=null||roots.Count==0)status.Text="연결된 로컬 드라이브 또는 USB를 확인해 줘.";
        Status(status.Text);
        diskKey.Focus();
    }
    bool refreshing;
    void ResetResults(){
        data.Clear();filter.Clear();RefreshList();status.Text="드라이브 선택 후 분석 시작";
    }
    public Storage(){
        Font=new Font("한컴 고딕",9);ForeColor=Color.WhiteSmoke;BackColor=Color.FromArgb(17,18,21);
        drive.DropDownStyle=sort.DropDownStyle=ComboBoxStyle.DropDownList;
        drive.Visible=sort.Visible=false;
        diskKey.Click+=delegate{Options(drive,"드라이브 선택");};
        sortKey.Click+=delegate{Options(sort,"폴더 정렬");};
        drive.SelectedIndexChanged+=delegate{diskKey.Text=drive.Text+"  ▾";};
        sort.SelectedIndexChanged+=delegate{sortKey.Text=sort.Text+"  ▾";};
        sort.Items.AddRange(new[]{"파일 수 순","용량 순","전체 파일 수 순","전체 용량 순"});sort.SelectedIndex=0;
        status.Text="드라이브 선택 후 분석 시작";
        status.TextChanged+=delegate{if(Status!=null)Status(status.Text);};
        scan.Text="분석 시작";
        list.View=View.Details;list.FullRowSelect=true;list.MultiSelect=false;list.HideSelection=false;
        list.BorderStyle=BorderStyle.None;list.ShowItemToolTips=true;
        list.OwnerDraw=true;
        list.DrawColumnHeader+=delegate(object o,DrawListViewColumnHeaderEventArgs e){
            e.Graphics.FillRectangle(Brushes.Black,e.Bounds);
            TextRenderer.DrawText(e.Graphics,e.Header.Text,Font,e.Bounds,Color.Gainsboro,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
        };
        list.DrawSubItem+=delegate(object o,DrawListViewSubItemEventArgs e){e.DrawDefault=true;};
        list.Columns.Add("폴더",200);list.Columns.Add("파일 수",62);list.Columns.Add("용량",80);list.Columns.Add("하위 포함 수",80);list.Columns.Add("하위 포함 용량",98);
        choose.Text="폴더 미리보기";choose.Enabled=false;
        Controls.AddRange(new Control[]{diskKey,sortKey,drive,sort,scan,list,back,choose,filter,find});
        foreach(Control c in Controls){c.BackColor=BackColor;c.ForeColor=Color.WhiteSmoke;}
        filter.BorderStyle=BorderStyle.FixedSingle;
        list.HeaderStyle=ColumnHeaderStyle.Nonclickable;
        back.Click+=delegate{Back();};
        Resize+=delegate{Arrange();};
        Arrange();
        drive.SelectedIndexChanged+=delegate{if(!refreshing)ResetResults();};
        sort.SelectedIndexChanged+=delegate{RefreshList();};filter.TextChanged+=delegate{RefreshList();};
        list.SelectedIndexChanged+=delegate{choose.Enabled=list.SelectedItems.Count==1 && Meter.Safe((string)list.SelectedItems[0].Tag);};
        list.DoubleClick+=delegate{if(choose.Enabled)choose.PerformClick();};
        choose.Click+=delegate{if(list.SelectedItems.Count==1 && !Running)LeaveMap((string)list.SelectedItems[0].Tag);};
        scan.Click+=Start;
    }
    void Arrange(){
        if(Width<520 || Height<145)return;
        diskKey.SetBounds(0,0,197,34);scan.SetBounds(198,0,99,34);
        sortKey.SetBounds(300,0,111,34);find.SetBounds(410,5,36,24);filter.SetBounds(448,6,Width-450,26);
        list.SetBounds(0,43,Width,Height-88);
        list.Columns[0].Width=Width-343;
        back.SetBounds(0,Height-39,102,36);choose.SetBounds(Width-155,Height-39,155,36);
    }
    void RefreshList(){
        choose.Enabled=false;list.BeginUpdate();list.Items.Clear();int i=sort.SelectedIndex;
        foreach(var n in data.Where(x=>x.Parent!=null && x.Count>0 && x.Path.IndexOf(filter.Text,StringComparison.OrdinalIgnoreCase)>=0)
            .OrderByDescending(x=>i==0?x.Here:i==1?x.LocalBytes:i==2?x.Count:x.Bytes).Take(500)){
            var item=new ListViewItem(new[]{n.Path,n.Here.ToString("N0"),Meter.SizeOf(n.LocalBytes),n.Count.ToString("N0"),Meter.SizeOf(n.Bytes)}){Tag=n.Path};
            item.ToolTipText=n.Path;
            item.BackColor=Desk.RowShade(list.Items.Count);
            if(!Meter.Safe(n.Path))item.ForeColor=Color.LightSlateGray;
            list.Items.Add(item);
        }
        list.EndUpdate();
    }
    async void Start(object sender,EventArgs e){
        if(token!=null){token.Cancel();return;}
        if(drive.SelectedIndex<0)return;
        string path=roots[drive.SelectedIndex];
        status.Text=path+"  드라이브 분석 중…";filter.Clear();
        token=new CancellationTokenSource();Activity(true);scan.Text="분석 중단";sortKey.Enabled=diskKey.Enabled=drive.Enabled=false;data.Clear();RefreshList();
        var meter=new Meter();
        using(var timer=new System.Windows.Forms.Timer{Interval=200}){
            timer.Tick+=delegate{status.Text=Interlocked.Read(ref meter.Seen).ToString("N0")+"개 파일 확인 중… · "+path;};timer.Start();
            try{
                data=await Task.Run(()=>meter.Read(path,token.Token));timer.Stop();token.Token.ThrowIfCancellationRequested();
                status.Text=String.Format("파일 {0:N0}개   ·   {1}   ·   제외 {2:N0}건   ·   상위 500개",meter.Seen,Meter.SizeOf(data[0].Bytes),meter.Ignored);
                RefreshList();
            }catch(OperationCanceledException){status.Text="분석을 중단했어.";}catch(Exception ex){status.Text=ex.Message;}
            finally{
                timer.Stop();token.Dispose();token=null;scan.Text="분석 시작";sortKey.Enabled=diskKey.Enabled=drive.Enabled=true;Activity(false);
                if(leaveAfterStop){leaveAfterStop=false;LeaveMap(null);}
            }
        }
    }
}
