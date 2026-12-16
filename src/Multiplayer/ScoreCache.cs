using System;
using System.Collections.Generic;

namespace LevelBrowser
{
    // One cache per displayed seat. Never reuse the previous occupant's saves.
    internal sealed class ScoreCache
    {
        sealed class Entry
        {
            internal string Payload;
            internal LevelScore[] Slots;
        }

        ulong owner;
        readonly Dictionary<string,Entry> entries=new Dictionary<string,Entry>();

        internal void Assign(ulong peer)
        {
            if (owner==peer) return;
            entries.Clear();
            owner=peer;
        }

        internal LevelScore[] Get(ulong peer,string query)
        {
            Entry entry;
            return peer!=0&&peer==owner&&entries.TryGetValue(query,out entry)?entry.Slots:null;
        }

        internal bool Store(string query,string payload,bool direct)
        {
            if (owner==0||string.IsNullOrEmpty(payload)||payload.Length>2400) return false;
            Entry cached;
            if (entries.TryGetValue(query,out cached)&&cached.Payload==payload) return true;
            // The shared cursor broadcast omits the score/time prefix. Prefer
            // a targeted reply and never replace it with an ambiguous broadcast.
            if (!direct&&cached!=null) return true;
            string key=direct?query:query.Substring(1);
            if (!payload.StartsWith(key+"|",StringComparison.Ordinal)) return false;
            var fields=payload.Split('|');
            if (fields.Length!=4) return false;
            var slots=new LevelScore[3];
            for (int i=0;i<3;i++)
            {
                if (fields[i+1]=="-") continue;
                var score=LevelScore.Decode(fields[i+1]);
                if (score==null||(score.Seconds>0)!=(query[0]=='T')) return false;
                slots[i]=score;
            }
            entries[query]=new Entry { Payload=payload, Slots=slots };
            return true;
        }
    }
}
