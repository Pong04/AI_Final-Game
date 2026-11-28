using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityEngine
{
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType value) {} }
    public struct Vector2Int { public int x,y; public Vector2Int(int x,int y) { this.x=x;this.y=y; } }
    public struct Vector2
    {
        public float x,y;
        public static explicit operator Vector2(Vector2Int v) => new Vector2{x=v.x,y=v.y};
        public static Vector2 operator -(Vector2 a,Vector2 b) => new Vector2{x=a.x-b.x,y=a.y-b.y};
        public float sqrMagnitude => x*x+y*y;
    }
    public struct Resolution { public int width,height; }
    public class Display { public static Display main; public int systemWidth,systemHeight; }
    public enum FullScreenMode { FullScreenWindow, Windowed }
    public static class Application { public static bool isEditor; }
    public static class AudioListener { public static float volume; }
    public static class Mathf
    {
        public static int Max(int a,int b) => Math.Max(a,b);
        public static int Clamp(int n,int min,int max) => Math.Clamp(n,min,max);
        public static float Clamp01(float f) => Math.Clamp(f,0f,1f);
    }
    public static class PlayerPrefs
    {
        private static Dictionary<string,int> ints = new Dictionary<string,int>();
        public static int GetInt(string k,int d) => ints.TryGetValue(k,out int v)?v:d;
        public static void SetInt(string k,int v) => ints[k]=v;
        public static float GetFloat(string k,float d) => d;
        public static void SetFloat(string k,float v) {}
        public static void Save() {}
    }
    public static class Screen
    {
        public static int width=800,height=600, requestedWidth,requestedHeight;
        public static bool fullScreen;
        public static Resolution currentResolution = new Resolution{width=800,height=600};
        public static Resolution[] resolutions;
        public static FullScreenMode mode;
        public static void SetResolution(int w,int h,FullScreenMode m) { requestedWidth=w;requestedHeight=h;mode=m; }
    }
}
public static class ResolutionRegression
{
    static void Check(bool condition,string message) { if(!condition) throw new Exception(message); }
    public static void Main()
    {
        Check(GamePreferences.Master==1f && GamePreferences.Music==0.4f && GamePreferences.Effects==0.5f,"default audio levels must be 100/40/50");
        UnityEngine.Screen.resolutions = new[]{new UnityEngine.Resolution{width=800,height=600},new UnityEngine.Resolution{width=1280,height=720},new UnityEngine.Resolution{width=1920,height=1080}};
        Check(GamePreferences.GetResolutions().Any(s=>s.x==1920&&s.y==1080),"800x600 startup removed larger supported resolutions");
        GamePreferences.ApplyDisplay();
        Check(UnityEngine.Screen.requestedWidth==1920&&UnityEngine.Screen.requestedHeight==1080,"first launch did not default to 1920x1080");
        GamePreferences.SetResolution(new UnityEngine.Vector2Int(1920,1080));
        Check(UnityEngine.Screen.requestedWidth==1920&&UnityEngine.Screen.requestedHeight==1080,"selected size not submitted");
        // Model Unity's deferred application: Screen.width still reports 800 here.
        GamePreferences.SetResolution(new UnityEngine.Vector2Int(1280,720));
        Check(UnityEngine.Screen.requestedWidth==1280,"rapid selection reverted to stale framebuffer size");
        GamePreferences.SetFullscreen(true);
        Check(UnityEngine.Screen.mode==UnityEngine.FullScreenMode.FullScreenWindow&&UnityEngine.Screen.requestedWidth==1280,"fullscreen lost selected resolution");
        GamePreferences.SetFullscreen(false);
        Check(UnityEngine.Screen.mode==UnityEngine.FullScreenMode.Windowed,"window mode not applied");
        UnityEngine.Screen.resolutions=Array.Empty<UnityEngine.Resolution>();
        UnityEngine.Display.main=new UnityEngine.Display{systemWidth=1920,systemHeight=1080};
        Check(GamePreferences.GetResolutions().Any(s=>s.x==1920),"display fallback lost native resolution");
        GamePreferences.ApplyDisplay();
        Check(UnityEngine.Screen.requestedWidth==1280,"saved resolution not restored");
        UnityEngine.Application.isEditor=true;
        GamePreferences.SetResolution(new UnityEngine.Vector2Int(1600,900));
        Check(UnityEngine.Screen.requestedWidth==1280,"editor display unexpectedly changed");
        Console.WriteLine("PASS: 800x600 startup, larger modes, deferred/rapid changes, fullscreen/window mode, display fallback, saved settings and editor guard.");
    }
}
