using System;
using System.Collections.Generic;
using MultiplayerSFS.Mod;
using SFS.Parts;
using UnityEngine;

namespace UnityEngine
{
    public class MonoBehaviour { }
    public static class Time { public static float unscaledTime; }
    public static class Debug { public static void LogWarning(string msg) { Console.WriteLine(msg); } }
    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r=r; this.g=g; this.b=b; this.a=a; }
        public static Color white { get { return new Color(1,1,1,1); } }
        public static bool operator ==(Color x, Color y) { return x.r==y.r && x.g==y.g && x.b==y.b && x.a==y.a; }
        public static bool operator !=(Color x, Color y) { return !(x==y); }
        public override bool Equals(object o) { return o is Color && this == (Color)o; }
        public override int GetHashCode() { return 0; }
    }
    public class SpriteRenderer { public Color color; }
    public class MeshRenderer { }
    public class Mesh
    {
        private Color[] values = new Color[0];
        public bool isReadable = true;
        public int vertexCount;
        public Color[] colors { get { return (Color[])values.Clone(); } set { values = (Color[])value.Clone(); } }
    }
    public class MeshFilter
    {
        public Mesh sharedMesh;
        public Mesh mesh { get { return sharedMesh; } }
        public T GetComponent<T>() where T : class, new() { return new T(); }
    }
}
namespace SFS.Parts
{
    public class Part
    {
        public SpriteRenderer[] sprites = new SpriteRenderer[0];
        public MeshFilter[] filters = new MeshFilter[0];
        public T[] GetComponentsInChildren<T>(bool inactive)
        {
            return typeof(T) == typeof(SpriteRenderer) ? (T[])(object)sprites : (T[])(object)filters;
        }
    }
}
namespace MultiplayerSFS.Mod
{
    internal static class ClientManager { public static bool multiplayerEnabled; }
    internal class Number { public int Value; }
    internal class LocalPlayer { public Number controlledRocket; public Color iconColor; }
    internal class LocalRocket { public object rocket; public Dictionary<int, Part> parts; }
    internal static class LocalManager
    {
        public static Dictionary<int,LocalPlayer> players;
        public static Dictionary<int,LocalRocket> syncedRockets;
    }
}
public static class RocketColorTests
{
    static void Check(bool value) { if (!value) throw new Exception("Rocket color test failed."); }
    public static void Main()
    {
        Color red = new Color(1,0,0,1);
        Color blue = new Color(0,0,1,1);
        Mesh mesh = new Mesh { vertexCount=2 };
        MeshFilter filter = new MeshFilter { sharedMesh=mesh };
        SpriteRenderer sprite = new SpriteRenderer { color=Color.white };
        Part part = new Part { filters=new[] { filter }, sprites=new[] { sprite } };
        LocalManager.players = new Dictionary<int,LocalPlayer> { {1, new LocalPlayer { controlledRocket=new Number { Value=42 }, iconColor=red }} };
        LocalManager.syncedRockets = new Dictionary<int,LocalRocket> { {42,new LocalRocket { rocket=new object(),parts=new Dictionary<int,Part> { {1,part} } }} };
        ClientManager.multiplayerEnabled=true;
        RocketColors.Enabled=true;
        RocketColors.Update();
        Check(mesh.colors.Length==2 && mesh.colors[0]==red && sprite.color==red);
        Time.unscaledTime=1;
        LocalManager.players[1].iconColor=blue;
        RocketColors.Update();
        Check(mesh.colors[0]==blue && sprite.color==blue);
        // A game-side color change becomes the new baseline, rather than being overwritten on restore.
        Color gray = new Color(.5f,.5f,.5f,1);
        mesh.colors = new[] { gray,gray };
        Time.unscaledTime=2;
        RocketColors.Update();
        Check(mesh.colors[0]==new Color(0,0,.5f,1));
        RocketColors.Enabled=false;
        RocketColors.Update();
        Check(mesh.colors[0]==gray && sprite.color==Color.white);
        // A mesh without existing vertex colors returns to the empty array when disabled.
        Mesh empty = new Mesh { vertexCount=1 };
        filter.sharedMesh=empty;
        RocketColors.Enabled=true;
        RocketColors.Update();
        Check(empty.colors.Length==1);
        RocketColors.Enabled=false;
        RocketColors.Update();
        Check(empty.colors.Length==0);
        Console.WriteLine("Rocket mesh and sprite tint behavior passed with simulated renderers.");
    }
}
