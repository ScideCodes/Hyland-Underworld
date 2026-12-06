using System;
using System.Collections.Generic;
using System.IO;
using MelonLoader.Utils;
using S1API.Entities.NPCs;
using UnityEngine;
using SNpc = S1API.Entities.NPC;

namespace HylandUnderworld
{
    /// <summary>
    /// The loading screen runs before NPCs exist, so mugshots are saved to UserData\HylandUnderworld\board while a world is live
    /// (vince.png, nelson.png, npc_&lt;id&gt;.png + npc_&lt;id&gt;.txt with "Full Name\nRegion") and read back from there.
    /// </summary>
    internal static class BoardCache
    {
        internal static string Dir => Path.Combine(MelonEnvironment.UserDataDirectory, "HylandUnderworld", "board");
        private static float _next;
        private static readonly Dictionary<string, Sprite> Loaded = new Dictionary<string, Sprite>();
        private static readonly HashSet<string> Warned = new HashSet<string>();

        /// <summary>Call from the 1s poll while a world is live.</summary>
        internal static void Poll()
        {
            float now = Time.realtimeSinceStartup; if (now < _next) return; _next = now + 15f;
            try
            {
                Directory.CreateDirectory(Dir);
                // Vince has no avatar (non-physical), his Icon is the default contact sprite: never cache it.
                try { string vf = Path.Combine(Dir, "vince.png"); if (File.Exists(vf)) File.Delete(vf); } catch { }
                Save("nelson", () => SNpc.Get<UncleNelson>()?.Icon);
                var id = Act2.RatId;
                if (!string.IsNullOrEmpty(id))
                {
                    var n = GameNpcs.Find(id);
                    if (n != null)
                    {
                        string txt = Path.Combine(Dir, "npc_" + id + ".txt");
                        if (!File.Exists(txt)) File.WriteAllText(txt, GameNpcs.FullName(n) + "\n" + GameNpcs.Region(n));
                        Save("npc_" + id, () => n.MugshotSprite);
                    }
                }
            }
            catch (Exception e) { Log.Err("BoardCache.Poll", e); }
        }

        private static void Save(string key, Func<Sprite> get)
        {
            string f = Path.Combine(Dir, key + ".png"); if (File.Exists(f)) return;
            try
            {
                var sp = get();
                if (sp == null || sp.texture == null) { if (Warned.Add(key)) Log.Msg($"BoardCache: no sprite for '{key}' yet."); return; }
                var bytes = ToPng(sp); if (bytes == null) return;
                File.WriteAllBytes(f, bytes);
                Log.Msg($"BoardCache: saved {key}.png ({bytes.Length} bytes)");
            }
            catch (Exception e) { Log.Err("BoardCache.Save " + key, e); }
        }

        private static byte[] ToPng(Sprite sp)
        {
            var tex = sp.texture; var r = sp.textureRect;
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(tex, rt); RenderTexture.active = rt;
                var o = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
                o.ReadPixels(new Rect(r.x, r.y, r.width, r.height), 0, 0); o.Apply();
                byte[] b = ImageConversion.EncodeToPNG(o);
                UnityEngine.Object.Destroy(o);
                return b;
            }
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
        }

        internal static Sprite Photo(string key)
        {
            if (Loaded.TryGetValue(key, out var s) && s != null) return s;
            try
            {
                string f = Path.Combine(Dir, key + ".png"); if (!File.Exists(f)) return null;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!ImageConversion.LoadImage(t, File.ReadAllBytes(f))) return null;
                return Loaded[key] = Gfx.Finish(t);
            }
            catch (Exception e) { Log.Err("BoardCache.Photo " + key, e); return null; }
        }

        /// <summary>Cached "Full Name" and "Region" for an NPC id (nulls when never cached).</summary>
        internal static (string name, string region) Info(string id)
        {
            try
            {
                string f = Path.Combine(Dir, "npc_" + id + ".txt"); if (!File.Exists(f)) return (null, null);
                var l = File.ReadAllLines(f);
                return (l.Length > 0 ? l[0] : null, l.Length > 1 ? l[1] : null);
            }
            catch { return (null, null); }
        }
    }
}
