using System;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

class ActionKey:Button {
    bool over,down;
    public int style;
    public ActionKey(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;DoubleBuffered=true;Cursor=Cursors.Hand;}
    protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=down=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
        var amber=Color.FromArgb(255,179,93);
        var text=!Enabled?Color.FromArgb(138,139,145):over||style==1?amber:style==3?Color.FromArgb(244,151,120):ForeColor;
        var rect=ClientRectangle;
        if(style==5){
            int h=Height-4;
            using(var path=new GraphicsPath())using(var b=new SolidBrush(!Enabled?Color.FromArgb(71,64,55):over?Color.PeachPuff:amber)){
                path.AddArc(1,2,h,h,90,180);path.AddArc(Width-h-2,2,h,h,270,180);path.CloseFigure();g.FillPath(b,path);
            }
            TextRenderer.DrawText(g,Text,Font,rect,Enabled?Color.FromArgb(22,18,14):Color.Silver,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
            return;
        }
        if((over||Text.Contains("Esc")||Text.Contains("▾")||Text=="전체 선택")&&Height>12&&Width>18){
            using(var path=new GraphicsPath())using(var bg=new SolidBrush(over?Color.FromArgb(65,51,38):Color.FromArgb(39,41,47))){
                int w=Width-14,h=Height-14;
                path.AddArc(2,3,10,10,180,90);path.AddArc(w,3,10,10,270,90);
                path.AddArc(w,h,10,10,0,90);path.AddArc(2,h,10,10,90,90);
                path.CloseFigure();g.FillPath(bg,path);
            }
        }
        if(down)g.TranslateTransform(0,1);
        using(var pen=new Pen(text,1.8f)){
            pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
            int y=Height/2;
            if(Text.Contains("선택 정리")||Text.Contains("미리보기")){
                int x=Width-22;
                using(var b=new SolidBrush(Enabled?amber:Color.FromArgb(57,57,60)))g.FillEllipse(b,x-18,y-18,36,36);
                pen.Color=Enabled?Color.Black:text;
                g.DrawLine(pen,x-7,y,x+7,y);g.DrawLines(pen,new[]{new Point(x+1,y-6),new Point(x+7,y),new Point(x+1,y+6)});
                rect.Width-=40;
            }else if(style!=0){
                int x=15;
                if(style==1){
                    g.DrawPolygon(pen,new[]{new Point(x-10,y-8),new Point(x-3,y-8),new Point(x,y-5),new Point(x+10,y-5),new Point(x+10,y+8),new Point(x-10,y+8)});
                    g.DrawLine(pen,x-10,y-2,x+10,y-2);
                }else if(style==2){
                    g.DrawEllipse(pen,x-9,y-9,18,18);g.DrawEllipse(pen,x-2,y-2,4,4);g.DrawLine(pen,x+6,y-6,x+3,y-3);
                }else{
                    g.DrawLines(pen,new[]{new Point(x-7,y-4),new Point(x-5,y+8),new Point(x+5,y+8),new Point(x+7,y-4)});
                    g.DrawLine(pen,x-9,y-7,x+9,y-7);g.DrawLine(pen,x-3,y-10,x+3,y-10);
                }
                rect.X+=25;rect.Width-=25;
            }
            if(Focused&&ShowFocusCues)g.DrawLine(pen,Width/2-7,Height-2,Width/2+7,Height-2);
        }
        TextRenderer.DrawText(g,Text,Font,rect,text,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }
}
