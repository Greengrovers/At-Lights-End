using System.Collections.Generic;
using UnityEngine;
using static AtLightsEnd.ClueBoardData;

namespace AtLightsEnd
{
    public sealed class ClueAttempt
    {
        public readonly ClueBoardData data;
        public readonly Vector2[] positions;
        public readonly HashSet<Link> links = new HashSet<Link>();
        public readonly HashSet<int> crossed = new HashSet<int>();
        public float Remaining { get; private set; }
        public int pin = -1;
        public ClueAttempt(ClueBoardData source)
        {
            data = source;
            positions = new Vector2[data.notes.Length];
            Reset();
        }
        public void Reset()
        {
            Remaining = Mathf.Max(1,data.seconds);
            pin = -1;
            links.Clear();
            crossed.Clear();
            for(int i=0;i<positions.Length;i++) positions[i] = data.notes[i].start;
        }
        public bool Tick(float dt)
        {
            Remaining -= dt;
            if(Remaining>0) return false;
            Reset();
            return true;
        }
        public void Pin(int i)
        {
            if(pin<0) { pin=i; return; }
            var link = new Link(pin,i);
            if(pin!=i && !links.Add(link)) links.Remove(link);
            pin=-1;
        }
        public static Area Quadrant(Vector2 point) => point.y < .5f ?
            (point.x < .5f ? Area.TopLeft : Area.TopRight) :
            (point.x < .5f ? Area.BottomLeft : Area.BottomRight);
        public bool Allowed(Vector2 point) => point.x<0 || System.Array.IndexOf(data.openAreas,Quadrant(point))>=0;
        public int Placed => System.Array.FindAll(positions,p=>p.x>=0).Length;
        public bool Correct()
        {
            if(data.requireLinks && !links.SetEquals(data.solution)) return false;
            if(data.checkNames && !crossed.SetEquals(data.crossed)) return false;
            int count=0;
            for(int i=0;i<positions.Length;i++)
            {
                if(positions[i].x<0)
                {
                    if(data.notes[i].mandatory)return false;
                    continue;
                }
                var target = data.notes[i].target;
                if(!Allowed(positions[i]) || Quadrant(positions[i])!=target) return false;
                count++;
            }
            return count>=Mathf.Max(1,data.required);
        }
    }
}
