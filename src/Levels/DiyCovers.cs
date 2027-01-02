using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace LevelBrowser
{
    internal sealed class DiyCovers
    {
        // Only the main thread owns Unity objects. Workers publish immutable
        // pixel data and never queue more work than the visible cards need.
        sealed class Read
        {
            internal DiyLibrary.Kitchen Kitchen;
            internal volatile bool Cancelled;
            internal volatile DirectCoverData Data;

            internal void Run(object state)
            {
                try
                {
                    Data=DirectCoverReader.ReadCover(Kitchen.Folder,Kitchen.Scene,()=>Cancelled);
                }
                catch (OperationCanceledException) { }
            }
        }

        sealed class Cover
        {
            internal Sprite Image;
            internal int Bytes, Frame;
        }

        readonly List<Read> reads=new List<Read>();
        readonly Dictionary<string,Cover> covers=new Dictionary<string,Cover>();
        int used;

        internal void CancelReads()
        {
            foreach (var read in reads) read.Cancelled=true;
            reads.Clear();
        }

        internal void Request(DiyLibrary.Kitchen kitchen,int frame)
        {
            if (kitchen.NoCover) return;
            if (covers.TryGetValue(kitchen.CoverKey,out var cover))
            {
                if (cover.Image)
                {
                    cover.Frame=frame;
                    kitchen.Image=cover.Image;
                    return;
                }
                Evict(kitchen.CoverKey);
            }
            if (reads.Count>=3) return;
            foreach (var pending in reads)
                if (pending.Kitchen.CoverKey==kitchen.CoverKey) return;
            var read=new Read { Kitchen=kitchen };
            if (ThreadPool.QueueUserWorkItem(read.Run)) reads.Add(read);
        }

        internal void Pump()
        {
            for (int i=reads.Count-1;i>=0;i--)
            {
                var read=reads[i];
                var data=read.Data;
                if (data==null) continue;
                reads.RemoveAt(i);
                var kitchen=read.Kitchen;
                if (data.Status==DirectCoverStatus.NoScreenshot) { kitchen.NoCover=true; continue; }
                if (data.Status!=DirectCoverStatus.Ok)
                {
                    kitchen.NoCover=true;
                    Debug.LogWarning("[LevelBrowser] Cannot read cover for "+kitchen.Scene+": "+data.FallbackReason);
                    continue;
                }
                Texture2D texture=null;
                try
                {
                    texture=new Texture2D(data.Width,data.Height,(TextureFormat)data.TextureFormat,false);
                    texture.LoadRawTextureData(data.RawData);
                    texture.Apply(false,true);
                    texture.wrapMode=TextureWrapMode.Clamp;
                    var rect=new Rect(data.RectX,data.RectY,data.RectWidth,data.RectHeight);
                    var image=Sprite.Create(texture,rect,new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                    if (!image) throw new InvalidOperationException("Cannot create cover sprite");
                    Store(kitchen,image,data.RawData.Length);
                    texture=null;
                }
                catch (Exception error)
                {
                    kitchen.NoCover=true;
                    Debug.LogWarning("[LevelBrowser] Cover upload: "+error.Message);
                }
                finally { if (texture) UnityEngine.Object.Destroy(texture); }
            }
        }

        void Store(DiyLibrary.Kitchen kitchen,Sprite image,int bytes)
        {
            if (covers.ContainsKey(kitchen.CoverKey)) Evict(kitchen.CoverKey);
            while (covers.Count>0 && (covers.Count>=192 || used+bytes>32*1024*1024))
            {
                string oldest=null;
                foreach (var pair in covers)
                    if (oldest==null || pair.Value.Frame<covers[oldest].Frame) oldest=pair.Key;
                Evict(oldest);
            }
            used+=bytes;
            kitchen.Image=image;
            covers.Add(kitchen.CoverKey,new Cover { Image=image,Bytes=bytes,Frame=Time.frameCount });
        }

        void Evict(string key)
        {
            var entry=covers[key];
            covers.Remove(key);
            used-=entry.Bytes;
            var sprite=entry.Image;
            if (!sprite) return;
            UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
        }

        internal void Clear()
        {
            CancelReads();
            foreach (string key in new List<string>(covers.Keys)) Evict(key);
            DirectCoverReader.ClearCache();
        }
    }
}
