using System;
using System.Drawing;
using System.Windows.Forms;

partial class Desk {
    int chosenWidth=650,chosenHeight=252;
    Rectangle startRect;
    Point startMouse;
    int edge;
    bool changing;
    internal int EdgeAt(Point screenPoint){
        if(buddy.cinema || WindowState!=FormWindowState.Normal)return 0;
        Point p=PointToClient(screenPoint);
        if(p.X< -15||p.X>Width+15||p.Y< -15||p.Y>Height+20)return 0;
        bool l=p.X<10,r=p.X>Width-11,t=p.Y<9,b=p.Y>Height-11;
        if(p.X>Width-29&&p.Y>Height-28)return 10;
        return (l?1:r?2:0)|(t?4:b?8:0);
    }
    internal bool StartEdge(Point pt){
        edge=EdgeAt(pt);
        if(edge==0)return false;
        startMouse=pt;startRect=Bounds;return true;
    }
    internal bool DragEdge(Control target,Point pt){
        int e=edge==0?EdgeAt(pt):edge;
        target.Cursor=e==0?Cursors.Default:e<4?Cursors.SizeWE:e==4||e==8?Cursors.SizeNS:e==5||e==10?Cursors.SizeNWSE:Cursors.SizeNESW;
        if(edge==0)return false;
        var bounds=ResizeRect(startRect,pt.X-startMouse.X,pt.Y-startMouse.Y,edge,expanded);
        chosenWidth=bounds.Width;
        if((edge&12)!=0)chosenHeight=bounds.Height;
        changing=true;
        try{
            Bounds=bounds;
            LayoutMode(false);
        }finally{changing=false;}
        return true;
    }
    internal static Rectangle ResizeRect(Rectangle r,int dx,int dy,int edge,bool expanded){
        int w=Math.Max(650,r.Width+((edge&1)!=0?-dx:(edge&2)!=0?dx:0));
        int h=Math.Max(expanded?392:252,r.Height+((edge&4)!=0?-dy:(edge&8)!=0?dy:0));
        return new Rectangle((edge&1)!=0?r.Right-w:r.Left,(edge&4)!=0?r.Bottom-h:r.Top,w,h);
    }
    internal void EndEdge(){edge=0;}
    void ResetWindow(){
        chosenWidth=650;chosenHeight=252;positioned=false;
        expanded=rows.Count>0 || (map!=null&&map.Visible);
        LayoutMode(false);
    }
}
