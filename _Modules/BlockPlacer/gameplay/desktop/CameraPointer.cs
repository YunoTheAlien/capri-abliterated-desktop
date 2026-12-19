using System.Runtime.InteropServices;
using System.Windows;

namespace BlockPlacer.Workshop;

// WPF can replay the last absolute menu position when CaptureMouse changes
// the target. MouseMove only wakes the frame. Sample the current screen pixel
// and compare it with the confirmed warp in that same coordinate system.
internal sealed class CameraPointer(Func<Point?> read,Func<Point,bool> move)
{
    [DllImport("user32.dll")]
    static extern bool GetCursorPos(out System.Drawing.Point position);
    [DllImport("user32.dll")]
    static extern bool SetCursorPos(int x,int y);

    public CameraPointer():this(
        ()=>GetCursorPos(out var pos)?new Point(pos.X,pos.Y):null,
        centre=>SetCursorPos((int)centre.X,(int)centre.Y)){}

    Point? origin;
    public void Reset()=>origin=null;
    public void Centre(Point centre){
        origin=null;
        if(move(centre) && read()==centre)origin=centre;
    }

    public Vector Read(Point centre){
        // After capture loss, a failed warp, or a window move, first establish
        // a fresh origin. Never turn by the distance back to the window.
        if(origin!=centre){
            Centre(centre);
            return default;
        }
        if(read() is not Point current){
            Reset();
            return default;
        }
        if(current==centre)return default;
        Centre(centre);
        return current-centre;
    }
}
