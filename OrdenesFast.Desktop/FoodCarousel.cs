using System.Drawing.Drawing2D;

namespace OrdenesFast.Desktop;

public sealed class FoodCarousel : Control
{
    private readonly List<Image> _images=[];
    private readonly System.Windows.Forms.Timer _timer=new(){Interval=5600};
    private int _index;
    public FoodCarousel()
    {
        DoubleBuffered=true;
        BackColor=Theme.Navy;
        var folder=Path.Combine(AppContext.BaseDirectory,"Assets","Carousel");
        if(Directory.Exists(folder))
        {
            foreach(var path in Directory.GetFiles(folder,"*.jpg").OrderBy(p=>int.TryParse(Path.GetFileNameWithoutExtension(p),out var number)?number:int.MaxValue))
            {
                try
                {
                    using var source=Image.FromFile(path);
                    _images.Add(new Bitmap(source));
                }
                catch(IOException){}
                catch(ArgumentException){}
            }
        }
        _timer.Tick+=(_,_)=>
        {
            if(_images.Count==0)return;
            _index=(_index+1)%_images.Count;
            Invalidate();
        };
        VisibleChanged+=(_,_)=>
        {
            if(Visible && _images.Count>1)_timer.Start();
            else _timer.Stop();
        };
        HandleCreated+=(_,_)=>{if(Visible && _images.Count>1)_timer.Start();};
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if(_images.Count==0 || ClientSize.Width==0 || ClientSize.Height==0)return;
        var img=_images[_index];
        float scale=Math.Max((float)ClientSize.Width/img.Width,(float)ClientSize.Height/img.Height);
        float w=img.Width*scale,h=img.Height*scale;
        var target=new RectangleF((ClientSize.Width-w)/2,(ClientSize.Height-h)/2,w,h);
        e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
        e.Graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;
        e.Graphics.DrawImage(img,target);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing)
        {
            _timer.Stop();_timer.Dispose();
            foreach(var img in _images)img.Dispose();
        }
        base.Dispose(disposing);
    }
}
