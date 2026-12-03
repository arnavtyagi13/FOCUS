using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal static class FocusStyle {
    internal static readonly Color Background=Color.FromArgb(23,27,30),Surface=Color.FromArgb(64,53,45),Ink=Color.FromArgb(230,203,165),Muted=Color.FromArgb(193,176,153),Accent=Color.FromArgb(221,160,82),Border=Color.FromArgb(112,87,61);
    internal static readonly Color Hover=Color.FromArgb(83,67,53),AccentInk=Color.FromArgb(47,33,23),AccentHover=Color.FromArgb(238,184,113),AccentPressed=Color.FromArgb(193,133,65);
    internal static readonly Color Paper=Color.FromArgb(230,203,165),PaperInk=Color.FromArgb(47,37,29),PaperMuted=Color.FromArgb(105,81,59),Indigo=Color.FromArgb(34,47,64);
    internal static void StyleSelector(ComboBox box){
        box.FlatStyle=FlatStyle.Flat;box.DrawMode=DrawMode.OwnerDrawFixed;box.ItemHeight=24;
        box.BackColor=Surface;box.ForeColor=Ink;
        box.DrawItem+=delegate(object sender,DrawItemEventArgs args){
            var fill=(args.State&DrawItemState.Selected)!=0?Hover:Surface;
            using(var brush=new SolidBrush(fill))args.Graphics.FillRectangle(brush,args.Bounds);
            string text=args.Index<0?box.Text:box.GetItemText(box.Items[args.Index]);
            TextRenderer.DrawText(args.Graphics,text,args.Font,new Rectangle(args.Bounds.X+8,args.Bounds.Y,args.Bounds.Width-16,args.Bounds.Height),box.Enabled?Ink:Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            args.DrawFocusRectangle();
        };
    }
    internal static void StyleList(ListBox box){
        box.DrawMode=DrawMode.OwnerDrawFixed;box.ItemHeight=28;
        box.DrawItem+=delegate(object sender,DrawItemEventArgs args){
            if(args.Index<0)return;bool selected=(args.State&DrawItemState.Selected)!=0;
            using(var brush=new SolidBrush(selected?Accent:Surface))args.Graphics.FillRectangle(brush,args.Bounds);
            TextRenderer.DrawText(args.Graphics,box.GetItemText(box.Items[args.Index]),box.Font,new Rectangle(args.Bounds.X+8,args.Bounds.Y,args.Bounds.Width-16,args.Bounds.Height),selected?AccentInk:Ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            args.DrawFocusRectangle();
        };
    }
}

/// <summary>One event-painted button across setup, home and session controls; no animation timer.</summary>
internal class FocusButton : Button {
    internal bool Quiet,OnPaper=false;
    bool hover,pressed;
    internal FocusButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;Font=new Font("Segoe UI",10,FontStyle.Bold);BackColor=FocusStyle.Background;ForeColor=FocusStyle.Ink;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);}
    protected override void OnMouseEnter(System.EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(System.EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){pressed=e.Button==MouseButtons.Left;Invalidate();base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnMouseCaptureChanged(System.EventArgs e){pressed=false;Invalidate();base.OnMouseCaptureChanged(e);}
    protected override void OnPaint(PaintEventArgs e){
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        Color fill=OnPaper?(hover||pressed?Color.FromArgb(213,184,145):FocusStyle.Paper):!Enabled?FocusStyle.Surface:Quiet?(hover||pressed?FocusStyle.Hover:FocusStyle.Surface):(pressed?FocusStyle.AccentPressed:hover?FocusStyle.AccentHover:FocusStyle.Accent);
        var bounds=new Rectangle(0,0,Width-1,Height-1);
        e.Graphics.DrawSurface(bounds,fill,Quiet?FocusStyle.Border:fill,10);
        if(!Quiet&&Width>350){e.Graphics.DrawLotus(new PointF(25,Height/2f+3),.55f,FocusStyle.AccentInk);e.Graphics.DrawLotus(new PointF(Width-25,Height/2f+3),.55f,FocusStyle.AccentInk);}
        var textBounds=Rectangle.Inflate(ClientRectangle,!Quiet&&Width>350?-42:-4,0);
        TextRenderer.DrawText(e.Graphics,Text,Font,textBounds,OnPaper?FocusStyle.PaperInk:!Enabled?FocusStyle.Muted:Quiet?ForeColor:FocusStyle.AccentInk,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-5,-5));
    }
}

/// <summary>Native checking, keyboard and accessibility behavior with less cramped rows.</summary>
internal sealed class FocusChoiceList : CheckedListBox {
    public override int ItemHeight {get{return base.ItemHeight+10;}set{base.ItemHeight=value;}}
}

internal static class SetupDrawing {
    internal static void DrawLotus(this Graphics graphics,PointF center,float scale,Color color){
        var saved=graphics.Save();graphics.TranslateTransform(center.X,center.Y);graphics.ScaleTransform(scale,scale);
        using(var pen=new Pen(color,1.5f)){
            graphics.DrawBezier(pen,0,8,-12,0,-7,-12,0,-18);graphics.DrawBezier(pen,0,-18,7,-12,12,0,0,8);
            graphics.DrawBezier(pen,0,8,-17,8,-22,-3,-20,-9);graphics.DrawBezier(pen,-20,-9,-10,-7,-3,-2,0,8);
            graphics.DrawBezier(pen,0,8,17,8,22,-3,20,-9);graphics.DrawBezier(pen,20,-9,10,-7,3,-2,0,8);
            graphics.DrawArc(pen,-22,-2,44,16,15,150);
        }graphics.Restore(saved);
    }
    internal static void DrawPaper(this Graphics graphics,Rectangle rect){
        using(var path=RoundedPath(rect,12))using(var fill=new LinearGradientBrush(rect,Color.FromArgb(239,218,188),FocusStyle.Paper,90f))using(var border=new Pen(FocusStyle.Accent)){
            graphics.FillPath(fill,path);graphics.DrawPath(border,path);
        }
        using(var pen=new Pen(Color.FromArgb(151,116,77))){
            foreach(int x in new[]{rect.Left+6,rect.Right-6})foreach(int y in new[]{rect.Top+6,rect.Bottom-6}){
                int dx=x<rect.Left+rect.Width/2?1:-1,dy=y<rect.Top+rect.Height/2?1:-1;
                graphics.DrawLine(pen,x,y,x+dx*12,y);graphics.DrawLine(pen,x,y,x,y+dy*12);
                graphics.DrawArc(pen,new Rectangle(x+(dx<0?-12:0),y+(dy<0?-12:0),12,12),0,360);
            }
        }
    }
    internal static void DrawSurface(this Graphics graphics,Rectangle rect,Color fill,Color border,int radius){
        using(var path=RoundedPath(rect,radius))using(var brush=new SolidBrush(fill))using(var pen=new Pen(border)){
            graphics.FillPath(brush,path);graphics.DrawPath(pen,path);
        }
    }
    internal static void FillRoundedRectangle(this Graphics graphics,Brush brush,Rectangle rect,int radius){
        using(var path=RoundedPath(rect,radius))graphics.FillPath(brush,path);
    }
    static GraphicsPath RoundedPath(Rectangle rect,int radius){
        var path=new GraphicsPath();int d=Math.Min(radius*2,Math.Min(rect.Width,rect.Height));
        path.AddArc(rect.Left,rect.Top,d,d,180,90);path.AddArc(rect.Right-d,rect.Top,d,d,270,90);
        path.AddArc(rect.Right-d,rect.Bottom-d,d,d,0,90);path.AddArc(rect.Left,rect.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
}
