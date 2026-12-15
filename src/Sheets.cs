using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

partial class Desk {
    [System.Runtime.InteropServices.DllImport("uxtheme.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr window,string app,string sub);
    internal static void ThemeScroll(Control c){
        c.HandleCreated+=delegate{if(Environment.OSVersion.Platform==PlatformID.Win32NT)SetWindowTheme(c.Handle,"DarkMode_Explorer",null);};
        if(c.IsHandleCreated)SetWindowTheme(c.Handle,"DarkMode_Explorer",null);
    }
    Panel sheet;
    Action dismiss;
    ContextMenuStrip activeMenu;
    readonly List<Control> covered=new List<Control>();
    Panel BeginSheet(string caption,Action cancel){
        if(sheet!=null)throw new InvalidOperationException("이미 열린 화면이 있어.");
        Expand(true);dismiss=cancel;
        foreach(Control c in Controls)if(c.Visible && c!=title && c!=sub && c.Text!="×" && c.Text!="—"){
            covered.Add(c);c.Visible=false;
        }
        var p=new Panel{BackColor=BackColor,ForeColor=light,Bounds=new Rectangle(grid.Left,grid.Top-48,grid.Width,move.Bottom-grid.Top+48)};
        sheet=p;
        p.Anchor=AnchorStyles.Left|AnchorStyles.Top;
        p.Tag=new Dictionary<Control,Rectangle>();
        Controls.Add(p);p.BringToFront();
        var heading=new SingleLineLabel{Text=caption,Font=new Font("맑은 고딕",11,FontStyle.Bold),ForeColor=mint,Bounds=new Rectangle(2,0,p.Width-95,31)};
        p.Controls.Add(heading);
        var exit=SheetButton("닫기   Esc",p.Width-91,0,90,0,cancel);
        exit.Focus();
        return p;
    }
    ActionKey SheetButton(string name,int x,int y,int w,int style,Action handler){
        var b=new ActionKey{Text=name,Bounds=new Rectangle(x,y,w,35),style=style,ForeColor=style==1?mint:light,Font=new Font("맑은 고딕",9,FontStyle.Bold)};
        b.Click+=delegate{handler();};sheet.Controls.Add(b);return b;
    }
    void ReflowSheet(){
        if(sheet==null)return;
        var initial=(Dictionary<Control,Rectangle>)sheet.Tag;
        if(initial.Count==0){
            initial.Add(sheet,sheet.Bounds);
            foreach(Control c in sheet.Controls)initial.Add(c,c.Bounds);
        }
        var origin=initial[sheet];
        var next=new Rectangle(grid.Left,grid.Top-48,grid.Width,move.Bottom-grid.Top+48);
        int dw=next.Width-origin.Width,dh=next.Height-origin.Height;
        sheet.SuspendLayout();sheet.Bounds=next;
        foreach(Control c in sheet.Controls){
            var r=initial[c];
            if(c is CheckBox || (c is Label && !(c is SingleLineLabel))){
                if(c is Label && ((Label)c).TextAlign==ContentAlignment.MiddleRight)r.X+=dw;
            }else if(c is Button){
                if(r.Right>=origin.Width-145 && r.Left>origin.Width/2-30)r.X+=dw;
                if(r.Top>=origin.Height-42)r.Y+=dh;
            }else{
                r.Width+=dw;
                if(c is ListBox || (c is TextBox && r.Height>100))r.Height+=dh;
                else if(r.Top>75 && !(c is ListBox))r.Y+=dh;
            }
            c.Bounds=r;
        }
        sheet.ResumeLayout();
    }
    void EndSheet(){
        if(sheet==null)return;
        var old=sheet;sheet=null;dismiss=null;activeMenu=null;
        Controls.Remove(old);
        foreach(var c in covered)c.Visible=true;
        covered.Clear();old.Dispose();Invalidate();
        BeginInvoke((Action)delegate{if(!IsDisposed && !busy && sheet==null && (map==null||!map.Visible))Expand(rows.Count>0);});
    }
    Task<bool> Ask(string text,string caption,string accept="확인"){
        var tcs=new TaskCompletionSource<bool>();
        Action<bool> finish=ok=>{EndSheet();tcs.TrySetResult(ok);};
        var p=BeginSheet(caption,()=>finish(false));
        var note=new TextBox{ReadOnly=true,Multiline=true,BorderStyle=BorderStyle.None,BackColor=BackColor,ForeColor=light,
            Font=new Font("맑은 고딕",10),ScrollBars=ScrollBars.None,Bounds=new Rectangle(6,40,p.Width-12,p.Height-87),
            Text=text.Replace("\r\n","\n").Replace("\n","\r\n")};
        ThemeScroll(note);p.Controls.Add(note);
        var lines=note.Text.Split('\n');
        if(lines.Length>6||note.Text.Length>255){
            note.ScrollBars=ScrollBars.Vertical;
        }
        SheetButton(accept,p.Width-137,p.Height-36,135,accept=="영구 삭제"?3:5,()=>finish(true));
        return tcs.Task;
    }
    async void Notify(string text){
        if(sheet==null)await Ask(text,"안내");
    }
    internal static Color RowShade(int index){
        return index%2==0?Color.FromArgb(34,36,41):Color.FromArgb(25,27,31);
    }
    static readonly Color ruleColor=Color.FromArgb(62,65,72);
    void DrawDrive(Graphics g,Rectangle r,DriveRow disk,Font strong){
        int x=r.Right-272,y=r.Y;
        var flags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
        var muted=Color.FromArgb(188,192,201);
        using(var line=new Pen(ruleColor)){
            g.DrawLine(line,x,y+12,x,r.Bottom-12);
            g.DrawLine(line,x+119,y+12,x+119,r.Bottom-12);
        }
        double used=disk.Total>0?Math.Min(1,Math.Max(0,1-disk.Free/(double)disk.Total)):0;
        var ink=used>=.9?mint:Color.FromArgb(127,204,191);
        TextRenderer.DrawText(g,disk.Root.Substring(0,2)+" 드라이브",strong,new Rectangle(38,y+8,x-124,24),light,flags);
        TextRenderer.DrawText(g,used.ToString("0%")+" 사용",Font,new Rectangle(x-89,y+8,75,24),ink,flags|TextFormatFlags.Right);
        var bar=new Rectangle(41,y+40,x-58,5);
        using(var track=new SolidBrush(Color.FromArgb(75,78,85)))g.FillRectangle(track,bar);
        bar.Width=(int)Math.Round(bar.Width*used);
        using(var fill=new SolidBrush(ink))g.FillRectangle(fill,bar);
        for(int i=0;i<2;i++){
            int left=x+i*119+6;
            TextRenderer.DrawText(g,i==0?"여유 공간":"전체 용량",Font,new Rectangle(left,y+6,101,20),muted,flags|TextFormatFlags.Right);
            TextRenderer.DrawText(g,Meter.SizeOf(i==0?disk.Free:disk.Total),strong,new Rectangle(left,y+26,101,25),i==0?ink:light,flags|TextFormatFlags.Right);
        }
    }
    ListBox SheetList(int y,int h,ContextMenuStrip model=null){
        bool drives=model!=null&&model.Items.Count>0&&model.Items[0].Tag is DriveRow;
        var box=new ListBox{BackColor=BackColor,ForeColor=light,BorderStyle=BorderStyle.None,DrawMode=DrawMode.OwnerDrawFixed,
            IntegralHeight=false,ItemHeight=drives?66:33,Bounds=new Rectangle(0,y,sheet.Width,h)};
        var strong=new Font("맑은 고딕",10,FontStyle.Bold);
        box.Disposed+=delegate{strong.Dispose();};
        int hover=-1;
        box.MouseMove+=delegate(object sender,MouseEventArgs e){
            int index=box.IndexFromPoint(e.Location);
            if(index==hover)return;
            hover=index;box.Cursor=index>=0?Cursors.Hand:Cursors.Default;box.Invalidate();
        };
        box.MouseLeave+=delegate{hover=-1;box.Cursor=Cursors.Default;box.Invalidate();};
        box.MouseWheel+=delegate{hover=-1;box.Invalidate();};
        box.Resize+=delegate{box.Invalidate();};
        box.DrawItem+=delegate(object s,DrawItemEventArgs e){
            if(e.Index<0 || e.Index>=box.Items.Count)return;
            if(model!=null&&e.Index>=model.Items.Count)return;
            var item=model==null?null:model.Items[e.Index];
            var option=item as ToolStripMenuItem;
            bool active=option!=null&&option.Checked;
            bool toggle=option!=null&&option.CheckOnClick;
            bool enabled=item==null||item.Enabled;
            bool hot=enabled&&(hover==e.Index||(e.State&DrawItemState.Selected)!=0);
            var g=e.Graphics;var r=e.Bounds;
            using(var clear=new SolidBrush(BackColor))g.FillRectangle(clear,r);
            if(drives)r.Height-=6;
            using(var bg=new SolidBrush(hot?Color.FromArgb(63,51,40):active?Color.FromArgb(46,39,33):RowShade(e.Index)))g.FillRectangle(bg,r);
            using(var line=new Pen(ruleColor))g.DrawLine(line,0,r.Bottom-1,r.Right,r.Bottom-1);
            if(active||hot)using(var edge=new SolidBrush(mint))g.FillRectangle(edge,0,r.Top,3,r.Height-1);
            int mid=r.Top+r.Height/2;
            var state=g.Save();
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(var pen=new Pen(hot||active?mint:Color.FromArgb(151,157,167),1.6f)){
                if(drives||(active&&!toggle)){
                    g.DrawEllipse(pen,14,mid-7,14,14);
                    if(active)g.DrawLines(pen,new[]{new Point(17,mid),new Point(20,mid+3),new Point(25,mid-3)});
                }
                if(toggle){
                    using(var rail=new Pen(active?mint:Color.FromArgb(85,89,99),16)){
                        rail.StartCap=rail.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                        g.DrawLine(rail,r.Right-37,mid,r.Right-22,mid);
                    }
                    g.FillEllipse(active?Brushes.Black:Brushes.WhiteSmoke,r.Right-(active?28:43),mid-6,12,12);
                }else if(enabled)g.DrawLines(pen,new[]{new Point(r.Right-21,mid-4),new Point(r.Right-17,mid),new Point(r.Right-21,mid+4)});
            }
            g.Restore(state);
            if(drives){DrawDrive(g,r,(DriveRow)item.Tag,strong);return;}
            int left=item==null?12:35;
            string label=item==null?box.Items[e.Index].ToString():item.Text.Replace("&&","&");
            TextRenderer.DrawText(g,label,box.Font,new Rectangle(left,r.Top,r.Width-left-(toggle?58:32),r.Height),!enabled?Color.Gray:hot||active?mint:light,
                TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
        };
        ThemeScroll(box);sheet.Controls.Add(box);return box;
    }
    void MenuPage(ContextMenuStrip model,string caption,bool transient=false){
        if(sheet!=null||busy)return;
        Action close=delegate{EndSheet();if(transient)model.Dispose();};
        var p=BeginSheet(caption,close);activeMenu=model;
        var box=SheetList(39,p.Height-39,model);
        foreach(ToolStripItem item in model.Items){
            var option=item as ToolStripMenuItem;
            box.Items.Add((option!=null&&option.Checked?"✓   ":"    ")+item.Text.Replace("&&","&"));
        }
        Action choose=delegate{
            if(box.SelectedIndex<0||box.SelectedIndex>=model.Items.Count)return;
            var item=model.Items[box.SelectedIndex];if(!item.Enabled)return;
            EndSheet();item.PerformClick();if(transient)model.Dispose();
        };
        box.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left&&box.IndexFromPoint(e.Location)>=0)choose();};
        box.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;choose();}};
        box.Focus();
    }
    async Task<string> Pick(string prompt,string path){
        var tcs=new TaskCompletionSource<string>();
        Action<string> finish=val=>{EndSheet();tcs.TrySetResult(val);};
        var p=BeginSheet(prompt,()=>finish(null));
        var field=new TextBox{BackColor=panel,ForeColor=light,BorderStyle=BorderStyle.FixedSingle,Bounds=new Rectangle(0,39,p.Width-90,26)};
        p.Controls.Add(field);
        var list=SheetList(71,p.Height-115);
        var targets=new List<string>();
        var hint=new SingleLineLabel{Bounds=new Rectangle(2,p.Height-34,p.Width-134,30),ForeColor=Color.Silver};
        p.Controls.Add(hint);
        string current="";
        Action<string> load=delegate(string dir){
            list.Items.Clear();targets.Clear();
            hint.Text="폴더를 두 번 누르거나 경로를 입력해.";
            field.Text=dir;current=dir;
            try{
                if(dir.Length==0){
                    foreach(var d in DriveInfo.GetDrives()){
                        if((d.DriveType==DriveType.Fixed||d.DriveType==DriveType.Removable)&&d.IsReady){
                            list.Items.Add("◉   "+d.Name);targets.Add(d.Name);
                        }
                    }
                    foreach(var f in new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)}){
                        if(Directory.Exists(f)){list.Items.Add("›   "+f);targets.Add(f);}
                    }
                }else{
                    var folder=new DirectoryInfo(dir);
                    if(!folder.Exists)throw new IOException();
                    field.Text=current=folder.FullName;
                    foreach(var child in folder.EnumerateDirectories().Where(d=>(d.Attributes&(FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.Hidden))==0).OrderBy(d=>d.Name)){
                        list.Items.Add("›   "+child.Name);targets.Add(child.FullName);
                    }
                }
            }catch(Exception){hint.Text="경로와 접근 권한을 확인해 줘.";}
        };
        Action enter=delegate{if(list.SelectedIndex>=0)load(targets[list.SelectedIndex]);};
        list.DoubleClick+=delegate{enter();};
        list.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;enter();}};
        list.SelectedIndexChanged+=delegate{if(list.SelectedIndex>=0)field.Text=targets[list.SelectedIndex];};
        field.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;load(field.Text.Trim());}};
        SheetButton("↑  상위",p.Width-87,31,87,0,delegate{
            try{var parent=current==""?null:Directory.GetParent(current);load(parent==null?"":parent.FullName);}catch(Exception){load("");}
        });
        SheetButton("선택",p.Width-115,p.Height-37,115,1,delegate{
            string target=field.Text.Trim();
            if(target.Length==2&&target[1]==':')target+="\\";
            if(target.Length<3||target[1]!=':'||target[2]!='\\'||!Directory.Exists(target)){hint.Text="로컬 폴더 또는 드라이브를 골라 줘.";return;}
            finish(Path.GetFullPath(target));
        });
        load(path);return await tcs.Task;
    }
    static string ShortPath(string path){
        return path.Length<=48?path:path.Substring(0,3)+"…"+path.Substring(path.Length-42);
    }
    static string FileSize(long bytes){
        return bytes<1024?bytes.ToString("N0")+" B":Meter.SizeOf(bytes);
    }
    ListBox FileRows(List<CleanPlan.Copy> files,bool report){
        var list=new ListBox{BackColor=BackColor,ForeColor=light,BorderStyle=BorderStyle.None,DrawMode=DrawMode.OwnerDrawFixed,
            IntegralHeight=false,ItemHeight=30,Bounds=new Rectangle(0,37,sheet.Width,(sheet.Height-(report?134:118))/30*30)};
        var normal=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
        var mono=new Font("Consolas",10);
        var badge=new Font("Segoe UI",8,FontStyle.Bold);
        var tip=new ToolTip{InitialDelay=300,ReshowDelay=100,AutoPopDelay=20000};
        list.Disposed+=delegate{mono.Dispose();badge.Dispose();tip.Dispose();};
        int hover=-1;
        list.MouseMove+=delegate(object sender,MouseEventArgs e){
            int i=list.IndexFromPoint(e.Location);
            if(i==hover)return;
            hover=i;
            tip.SetToolTip(list,i<0?"":(files[i].Destination??files[i].Source));
        };
        list.DrawItem+=delegate(object sender,DrawItemEventArgs e){
            if(e.Index<0||e.Index>=files.Count)return;
            var f=files[e.Index];
            var b=e.Bounds;
            var g=e.Graphics;
            bool hot=(e.State&DrawItemState.Selected)!=0;
            var type=Path.GetExtension(f.Source).TrimStart('.').ToUpperInvariant();if(type=="")type="CACHE";
            string group=Flow.Category(f.Source);
            var tint=group=="이미지"?Color.FromArgb(111,214,182):group=="영상"?Color.FromArgb(192,162,255):group=="문서"?Color.FromArgb(135,189,255):mint;
            if(report&&f.Destination==null){type="제외";tint=Color.LightSalmon;}
            using(var bg=new SolidBrush(hot?Color.FromArgb(48,42,36):RowShade(e.Index)))
                g.FillRectangle(bg,b);
            using(var line=new Pen(ruleColor))g.DrawLine(line,0,b.Bottom-1,b.Right,b.Bottom-1);
            using(var tag=new SolidBrush(tint))g.FillRectangle(tag,5,b.Top+9,2,13);
            TextRenderer.DrawText(g,type,badge,new Rectangle(13,b.Top,46,b.Height),tint,normal);
            TextRenderer.DrawText(g,Path.GetFileName(f.Source),Font,new Rectangle(62,b.Top,b.Width-165,b.Height),light,normal);
            TextRenderer.DrawText(g,FileSize(f.Bytes),mono,new Rectangle(b.Width-101,b.Top,94,b.Height),hot?mint:Color.Gainsboro,normal|TextFormatFlags.Right);
        };
        ThemeScroll(list);sheet.Controls.Add(list);list.BeginUpdate();
        foreach(var f in files)list.Items.Add(Path.GetFileName(f.Source));
        list.EndUpdate();
        return list;
    }
    Task<bool> ReviewFiles(List<CleanPlan.Copy> files,bool deleting){
        files=files.OrderByDescending(f=>f.Bytes).ThenBy(f=>f.Source).ToList();
        var tcs=new TaskCompletionSource<bool>();
        Action<bool> finish=ok=>{EndSheet();tcs.TrySetResult(ok);};
        string summary=(deleting?"삭제 대상":"정리 대상")+"    "+files.Count.ToString("N0")+"개   /   "+FileSize(files.Sum(f=>f.Bytes));
        var p=BeginSheet(summary,()=>finish(false));
        var list=FileRows(files,false);
        var location=new SingleLineLabel{Text="파일을 선택하면 경로가 보여.",ForeColor=Color.Silver,Bounds=new Rectangle(3,p.Height-80,p.Width-6,29)};
        p.Controls.Add(location);
        list.SelectedIndexChanged+=delegate{
            if(list.SelectedIndex>=0)location.Text=ShortPath(files[list.SelectedIndex].Source);
        };
        var note=new SingleLineLabel{Text=deleting?"목록 전체가 영구 삭제돼. 복구할 수 없어.":"보관 후 임시 휴지통을 비우면 공간이 확보돼.",
            ForeColor=deleting?Color.LightSalmon:Color.Silver,Bounds=new Rectangle(3,p.Height-42,p.Width-158,35)};
        p.Controls.Add(note);
        SheetButton(deleting?"영구 삭제":"일괄 정리",p.Width-142,p.Height-42,140,deleting?3:5,()=>finish(true));
        return tcs.Task;
    }
    void ShowReport(List<CleanPlan.Copy> files,string record){
        files=files.OrderByDescending(c=>c.Destination!=null).ThenByDescending(c=>c.Bytes).ThenBy(c=>c.Source).ToList();
        int n=files.Count(c=>c.Destination!=null);
        long bytes=files.Where(c=>c.Destination!=null).Sum(c=>c.Bytes);
        var p=BeginSheet("보관 내역   "+n+"개   /   "+FileSize(bytes)+(n<files.Count?"    ·    제외 "+(files.Count-n)+"개":""),EndSheet);
        var list=FileRows(files,true);
        var detail=new TextBox{ReadOnly=true,Multiline=true,WordWrap=false,BorderStyle=BorderStyle.None,BackColor=BackColor,ForeColor=Color.Silver,Bounds=new Rectangle(6,p.Height-91,p.Width-12,42),Font=new Font("맑은 고딕",9)};
        string fullPaths="";
        var detailTip=new ToolTip{AutoPopDelay=20000};
        detail.Disposed+=delegate{detailTip.Dispose();};
        detail.Text="파일을 선택하면 이전 위치와 보관 위치가 표시돼.";
        ThemeScroll(detail);p.Controls.Add(detail);
        var open=SheetButton("보관 폴더 열기",0,p.Height-38,142,1,delegate{
            if(list.SelectedIndex<0)return;
            var item=files[list.SelectedIndex];
            if(item.Destination==null)return;
            try{
                string dir=Path.GetDirectoryName(item.Destination);
                Flow.Check(dir);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir){UseShellExecute=true,Verb="open"});
            }catch(Exception ex){detail.Text=ex.Message;}
        });
        var restore=SheetButton("일괄 되돌리기",p.Width-137,p.Height-38,135,5,async delegate{
            EndSheet();
            if(await Ask("보관된 파일을 원래 폴더로 돌려놓을까? 변경되거나 이름이 충돌하는 파일은 그대로 둬.","최적화 복구","복구")){
                Run(()=>CleanPlan.Restore(record),"복구 중","undo");
            }else ShowReport(files,record);
        });
        restore.Enabled=n>0;
        var purge=SheetButton("이 작업 비우기",p.Width-284,p.Height-38,142,3,delegate{
            EndSheet();
            Purge(record,null,()=>ShowReport(files,record));
        });
        purge.Enabled=n>0;
        var copy=SheetButton("경로 복사",145,p.Height-38,97,0,delegate{
            try{Clipboard.SetText(fullPaths);}catch(Exception){System.Media.SystemSounds.Beep.Play();}
        });
        copy.Enabled=open.Enabled=false;
        list.SelectedIndexChanged+=delegate{
            if(list.SelectedIndex<0)return;
            var c=files[list.SelectedIndex];
            open.Enabled=c.Destination!=null;
            copy.Enabled=true;
            fullPaths="이전   "+c.Source+"\r\n"+(c.Destination==null?"제외   "+(c.Error??"이동 실패"):"보관   "+c.Destination);
            detailTip.SetToolTip(detail,fullPaths);
            detail.Text="이전    "+ShortPath(c.Source)+"\r\n"+(c.Destination==null?"제외    "+c.Error:"보관    "+ShortPath(c.Destination));
            detail.SelectionStart=0;detail.ScrollToCaret();
        };

    }
}


