using System;
using System.Drawing;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

/// <summary>Static, decorative artwork. Loaded only when painted and released with the home.</summary>
internal sealed class StudyArtwork : Control {
    Bitmap image;
    internal StudyArtwork(){DoubleBuffered=true;TabStop=false;BackColor=FocusStyle.Background;AccessibleRole=AccessibleRole.Graphic;AccessibleName="Scholar's study illustration";}
    protected override void OnPaint(PaintEventArgs args){
        base.OnPaint(args);
        if(image==null){
            using(var stream=typeof(StudyArtwork).Assembly.GetManifestResourceStream("Focus.Sanctuary.png")){
                if(stream==null)throw new InvalidOperationException("The study illustration is missing from this build.");
                using(var source=Image.FromStream(stream))image=new Bitmap(source);
            }
        }
        float scale=Math.Max((float)Width/image.Width,(float)Height/image.Height);
        var bounds=new RectangleF((Width-image.Width*scale)/2,0,image.Width*scale,image.Height*scale);
        args.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
        args.Graphics.DrawImage(image,bounds);
        using(var fade=new LinearGradientBrush(new Rectangle(0,0,48,Height),FocusStyle.Background,Color.Transparent,0f))args.Graphics.FillRectangle(fade,0,0,48,Height);
    }
    protected override void Dispose(bool disposing){if(disposing&&image!=null){image.Dispose();image=null;}base.Dispose(disposing);}
}

/// <summary>Keyboard-accessible navigation to the five study pages.</summary>
internal sealed class StudyRail : Panel {
    readonly StudyNavButton[] buttons;
    internal event Action<string> Selected;
    internal StudyRail(){
        DoubleBuffered=true;BackColor=FocusStyle.Indigo;AccessibleName="Study navigation";
        buttons=new[]{"Focus","Stats","Sessions","Library","Settings"}.Select((name,index)=>{
            var button=new StudyNavButton{Text=name,Left=6,Top=76+index*74,Width=88,Height=66,Active=index==0,AccessibleName=name,TabIndex=index};
            button.Click+=delegate{SetSelected(name);if(Selected!=null)Selected(name);};Controls.Add(button);return button;
        }).ToArray();
        SizeChanged+=delegate{foreach(var button in buttons)button.Width=Math.Max(40,Width-12);};
    }
    internal void SetSelected(string name){foreach(var button in buttons){button.Active=button.Text==name;button.Invalidate();}}
    internal void Choose(string name){buttons.First(button=>button.Text==name).PerformClick();}
    protected override void OnPaint(PaintEventArgs args){
        base.OnPaint(args);var graphics=args.Graphics;graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using(var pen=new Pen(FocusStyle.Border))graphics.DrawLine(pen,Width-1,0,Width-1,Height);
        graphics.DrawLotus(new PointF(Width/2f,40),.8f,FocusStyle.Accent);
        using(var pen=new Pen(FocusStyle.Border))for(int y=Math.Max(476,Height-100);y<Height-18;y+=22)
            graphics.DrawPolygon(pen,new[]{new Point(Width/2,y-10),new Point(Width/2+10,y),new Point(Width/2,y+10),new Point(Width/2-10,y)});
    }
}

internal sealed class StudyNavButton : Button {
    internal bool Active;
    bool hover;
    internal StudyNavButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;Font=new Font("Segoe UI",9);SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);}
    protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(FocusStyle.Indigo);
        if(Active||hover)g.DrawSurface(new Rectangle(0,0,Width-1,Height-1),Active?FocusStyle.Surface:FocusStyle.Background,FocusStyle.Accent,9);
        float x=Width/2f,y=23;
        using(var pen=new Pen(FocusStyle.Accent,1.4f)){
            if(Text=="Focus"){g.DrawEllipse(pen,x-10,y-10,20,20);g.DrawEllipse(pen,x-4,y-4,8,8);g.DrawLine(pen,x-14,y,x-7,y);g.DrawLine(pen,x+7,y,x+14,y);}
            else if(Text=="Stats"){for(int i=0;i<3;i++)g.DrawRectangle(pen,x-12+i*9,y+7-(i+1)*6,5,(i+1)*6);}
            else if(Text=="Sessions"){g.DrawRectangle(pen,x-11,y-8,22,19);g.DrawLine(pen,x-11,y-2,x+11,y-2);g.DrawLine(pen,x-6,y-12,x-6,y-5);g.DrawLine(pen,x+6,y-12,x+6,y-5);}
            else if(Text=="Library"){g.DrawRectangle(pen,x-12,y-9,12,20);g.DrawRectangle(pen,x,y-9,12,20);}
            else{g.DrawEllipse(pen,x-8,y-8,16,16);g.DrawEllipse(pen,x-3,y-3,6,6);for(int i=0;i<8;i++){double angle=i*Math.PI/4;g.DrawLine(pen,x+(float)Math.Cos(angle)*9,y+(float)Math.Sin(angle)*9,x+(float)Math.Cos(angle)*13,y+(float)Math.Sin(angle)*13);}}
        }
        TextRenderer.DrawText(g,Text,Font,new Rectangle(0,42,Width,20),FocusStyle.Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPrefix);
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4));
    }
}
