using System;
using UnityEngine;

namespace AtLightsEnd
{
    public sealed class ClueBoardData : ScriptableObject
    {
        public enum Area { Decoy, TopLeft, TopRight, BottomLeft, BottomRight }
        [Serializable] public class Note
        {
            [TextArea(1,4)] public string text;
            public Sprite picture;
            public Vector2 start;
            public Area target;
            public bool mandatory;
            public bool Correct => target != Area.Decoy;
        }
        [Serializable] public class Suspect
        {
            public DialogueCharacter character;
            public Sprite photo;
            public string name;
            public Rect crop = new Rect(0,0,1,1);
        }
        [Serializable] public struct Link : IEquatable<Link>
        {
            public int a,b;
            public Link(int first,int second) { a=first; b=second; }
            public bool Equals(Link other) => (a==other.a && b==other.b)||(a==other.b && b==other.a);
            public override bool Equals(object obj) => obj is Link l && Equals(l);
            public override int GetHashCode() => a ^ b;
        }
        [Min(1)] public int seconds = 60;
        [Min(1)] public int required = 5;
        public Area[] openAreas = {Area.TopLeft};
        public bool requireLinks;
        public DialogueAsset successThought;
        public DialogueAsset timeoutThought;
        public DialogueAsset readBook;
        public InventoryItem cluebook;
        public string heading = "Suicide suspects";
        public Note[] notes = Array.Empty<Note>();
        public Suspect[] people = Array.Empty<Suspect>();
        public Link[] solution = Array.Empty<Link>();
        public bool checkNames;
        public int[] crossed = Array.Empty<int>();
        public static ClueBoardData Load(int night) => Resources.Load<ClueBoardData>("ClueBoard/Night"+night);
    }
}
