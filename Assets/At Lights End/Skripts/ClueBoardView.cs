using System;
using UnityEngine;
using UnityEngine.UIElements;
using static AtLightsEnd.ClueBoardData;

namespace AtLightsEnd
{
    // One visual tree and the same hit testing in the editor and in the game.
    public sealed class ClueBoardView : VisualElement
    {
        public readonly ClueAttempt attempt;
        readonly ClueBoardData data;
        readonly VisualElement field, strings;
        readonly VisualElement[] cards, pins, strikes;
        readonly Label time, message;
        readonly bool edit;
        readonly Action solved;
        public Action<int> Selected;
        public Action Timeout;
        public bool Frozen;
        int moving=-1, pointer=-1;
        Vector2 offset;
        const float W=.146f, H=.133f, Tray=.32f;
        readonly int night;
        Vector2 original;
        public static Vector2 Slot(int i)=>new Vector2((.081f+.154f*(i%2)-Tray)/(1-Tray),.155f+.147f*(i/2));
        static float X(float x)=>Tray+x*(1-Tray);
        const string Ink="#36291F", Paper="#FFF2D4", Red="#9B2332", Dark="#30282A";
        static readonly string[] Colors={"#FFE297","#F4ECD5","#D5E4BC","#FAC4B0","#CFE4E8"};
        static Color C(string code) { ColorUtility.TryParseHtmlString(code,out var color); return color; }
        static Length P(float x)=>Length.Percent(x*100);
        static void Place(VisualElement e,float x,float y,float w,float h)
        {
            e.style.position=UnityEngine.UIElements.Position.Absolute; e.style.left=P(x); e.style.top=P(y);
            e.style.width=P(w); e.style.height=P(h);
        }
        static VisualElement Box(VisualElement parent,float x,float y,float w,float h,string color=null)
        {
            var e=new VisualElement();
            Place(e,x,y,w,h);
            if(color!=null) e.style.backgroundColor=C(color);
            parent.Add(e);
            return e;
        }
        Label Text(VisualElement parent,string text,float x,float y,float w,float h,float size,string color=Ink,bool bold=false)
        {
            var l=new Label(text);
            Place(l,x,y,w,h);
            l.style.marginLeft=l.style.marginTop=l.style.marginBottom=l.style.marginRight=0;
            l.style.paddingLeft=l.style.paddingTop=l.style.paddingBottom=l.style.paddingRight=0;
            l.style.color=C(color); l.style.whiteSpace=WhiteSpace.Normal;
            l.style.unityTextAlign=TextAnchor.MiddleCenter;
            l.style.unityFontStyleAndWeight=bold?FontStyle.Bold:FontStyle.Normal;
            l.style.overflow=Overflow.Hidden;
            l.pickingMode=PickingMode.Ignore;
            parent.Add(l);
            RegisterCallback<GeometryChangedEvent>(e=>l.style.fontSize=Mathf.Max(7,Mathf.Min(e.newRect.width/1600,e.newRect.height/900)*size));
            return l;
        }
        static void Click(VisualElement e,Action action)
        {
            e.RegisterCallback<PointerDownEvent>(evt=>{ if(evt.button==0){evt.StopPropagation();action();} });
        }
        public ClueBoardView(ClueBoardData source,int night,bool editing,Action onSolved)
        {
            this.night=night; data=source; attempt=new ClueAttempt(data); edit=editing; solved=onSolved;
            style.flexGrow=1; style.overflow=Overflow.Hidden;
            style.unityFont=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            style.backgroundColor=C("#583421");
            var wood=Box(this,.004f,.007f,.992f,.986f,"#99643D");
            var board=Box(wood,.008f,.014f,.984f,.972f,"#B98353");
            var cork=new Image
            {
                image=Resources.Load<Texture2D>("ClueBoard/Chipboard_tmelfglcw_4K_BaseColor"),
                scaleMode=ScaleMode.ScaleAndCrop,
                pickingMode=PickingMode.Ignore
            };
            Place(cork,0,0,1,1);
            board.Add(cork);
            var header=Box(board,0,0,1,.095f,Dark);
            Text(header,"NIGHT 0"+night+"    /    CLUE BOARD",0,0,.305f,1,26,Paper,true);
            message=Text(header,"",.31f,0,.55f,1,21,"#ECD4AC");
            time=Text(header,"",.86f,0,.14f,1,36,"#FFDC89",true);
            field=Box(board,.012f,.106f,.78f,.79f);
            Box(field,0,0,Tray-.005f,1,"#38261F77");
            Text(field,"CLUES",0,0,Tray,.07f,22,Paper,true);
            for(int i=0;i<4;i++)
            {
                bool open=Array.IndexOf(data.openAreas,(Area)(i+1))>=0;
                float x=X((i%2)*.5f),y=(i/2)*.5f;
                Text(field,"0"+(i+1),x,y,.047f,.052f,20,open?"#FFECCC":"#482B1FBB",true);
                if(open)Box(field,x+.05f,y+.023f,.27f,.004f,"#FFE9AFBB");
                else Text(field,"LOCKED",x+.09f,y+.21f,.16f,.08f,20,"#502C2080",true).name="locked"+i;
            }
            Box(field,X(.5f)-.002f,.48f,.004f,.04f,"#60371F70");
            Box(field,X(.5f)-.012f,.497f,.024f,.006f,"#60371F70");
            cards=new VisualElement[data.notes.Length]; pins=new VisualElement[cards.Length];
            for(int i=0;i<cards.Length;i++) AddCard(i);
            strings=Box(field,0,0,1,1);strings.pickingMode=PickingMode.Ignore;
            strings.generateVisualContent+=DrawLinks;
            strikes=new VisualElement[data.people.Length];
            var strip=Box(board,.806f,.118f,.18f,.76f,"#39211CA0");
            Text(strip,data.heading,0,.005f,1,.085f,25,Paper,true);
            for(int i=0;i<strikes.Length;i++) AddFace(strip,i);
            var footer=Box(board,0,.90f,1,.10f,Dark);
            Text(footer,"Drag notes   /   Click two pins to link or unlink   /   Click a name to cross it out",.01f,0,.67f,1,20,Paper);
            Control(footer,.694f,.11f,"Reset",()=>{ if(!Frozen){ResetLayout(); Info();} },"#F1D2BB");
            Control(footer,.817f,.17f,edit?"Save solution":"Check clues",Check,"#C3DEB0");
            Refresh();Info();
        }
        void Control(VisualElement parent,float x,float width,string title,Action run,string color)
        {
            var e=Box(parent,x,.16f,width,.68f,color);
            Text(e,title,0,0,1,1,22,Ink,true);
            e.RegisterCallback<PointerEnterEvent>(_=>e.style.backgroundColor=Color.white);
            e.RegisterCallback<PointerLeaveEvent>(_=>e.style.backgroundColor=C(color));
            Click(e,run);
        }
        void AddFace(VisualElement parent,int i)
        {
            var person=data.people[i];
            int cols=data.people.Length>3?2:1;
            float w=.94f/cols, h=.89f/Mathf.Max(3,Mathf.CeilToInt(data.people.Length/(float)cols));
            var face=Box(parent,.03f+w*(i%cols),.093f+h*(i/cols),w,h-.014f,Paper);
            Sprite sprite=person.photo?person.photo:person.character?person.character.portrait:null;
            if(sprite)
            {
                var image=new Image{image=sprite.texture,scaleMode=ScaleMode.ScaleToFit,uv=person.photo?UV(sprite):person.crop};
                Place(image,.035f,.04f,.93f,.70f); image.style.backgroundColor=C("#B5A89B");face.Add(image);
            }
            string name=string.IsNullOrEmpty(person.name)&&person.character?person.character.displayName:person.name;
            Text(face,name,0,.74f,1,.26f,23,Ink,true);
            strikes[i]=Box(face,.10f,.854f,.8f,.028f,Red);
            strikes[i].style.rotate=new Rotate(Angle.Degrees(-5));
            Click(face,()=>{ if(Frozen)return; if(!attempt.crossed.Add(i))attempt.crossed.Remove(i); Refresh();Info();});
        }
        static Rect UV(Sprite sprite)
        {
            var uv=UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
            return Rect.MinMaxRect(uv.x,uv.y,uv.z,uv.w);
        }
        public void AddHistory(ClueAttempt previous)
        {
            for(int i=0;i<previous.positions.Length;i++)
            {
                var p=previous.positions[i];
                if(p.x<0||attempt.Allowed(p))continue;
                var label=field.Q<Label>("locked"+((int)ClueAttempt.Quadrant(p)-1));
                if(label!=null)label.visible=false;
                var saved=Box(field,X(p.x)-W/2,p.y-H/2,W,H,"#E4D2B0");
                saved.pickingMode=PickingMode.Ignore;
                saved.SendToBack();
                Text(saved,previous.data.notes[i].text,.03f,.05f,.94f,.90f,16);
                saved.style.opacity=.8f;
            }
        }
        void AddCard(int i)
        {
            var n=data.notes[i];
            var card=cards[i]=Box(field,0,0,W,H);
            Box(card,.016f,.04f,1,1,"#321B1355");
            var paper=Box(card,0,0,1,1,Colors[i%Colors.Length]);
            paper.style.rotate=new Rotate(Angle.Degrees((i*7%5)-2));
            if(n.picture)
            {
                var image=new Image{sprite=n.picture,scaleMode=ScaleMode.ScaleToFit};
                Place(image,.05f,.08f,.9f,.55f); paper.Add(image);
            }
            Text(paper,n.text,.05f,n.picture ? .63f:.15f,.90f,n.picture ? .36f:.79f,
                n.picture?13:(n.text?.Length>30?16:19),Ink,true);
            var pin=pins[i]=Box(card,.40f,-.09f,.20f,.30f);
            pin.generateVisualContent+=ctx=>{
                var pen=ctx.painter2D;
                float r=Mathf.Min(pin.contentRect.width,pin.contentRect.height)*.31f;
                void Dot(Vector2 pos,float radius,string color)
                {
                    pen.fillColor=C(color);pen.BeginPath();pen.Arc(pos,radius,Angle.Degrees(0),Angle.Degrees(360));pen.Fill();
                }
                var p=pin.contentRect.center;
                Dot(p+new Vector2(2,3),r,"#40231A77");
                Dot(p,r,attempt.pin==i?"#257A86":"#9A1E2B");
                Dot(p-Vector2.one*r*.26f,r*.54f,attempt.pin==i?"#69F2EB":"#EA5351");
                Dot(p-Vector2.one*r*.41f,r*.19f,"#FFF4E4");
            };
            Click(pin,()=>{ if(Frozen)return; attempt.Pin(i);Refresh();Info();});
            card.RegisterCallback<PointerDownEvent>(e=>{
                if(Frozen||e.button!=0||moving>=0)return;
                Selected?.Invoke(i);
                if(attempt.pin>=0){ attempt.Pin(i);Refresh();Info();return; }
                card.BringToFront();strings.BringToFront();
                moving=i;pointer=e.pointerId;original=attempt.positions[i];offset=original-Point(e.position);
                card.CapturePointer(pointer);
                e.StopPropagation();
            });
            card.RegisterCallback<PointerMoveEvent>(e=>{
                if(moving!=i||e.pointerId!=pointer)return;
                attempt.positions[i]=Clamp(Point(e.position)+offset);
                Position(i); strings.MarkDirtyRepaint();
            });
            card.RegisterCallback<PointerUpEvent>(e=>{
                if(moving!=i||pointer!=e.pointerId)return;
                var point=Clamp(Point(e.position)+offset);
                bool rejected=!attempt.Allowed(point);
                if(rejected)attempt.positions[i]=original;
                else if(point.x<0)attempt.positions[i]=data.notes[i].start.x<0?data.notes[i].start:Slot(i);
                else
                {
                    float margin=W/(2*(1-Tray))+.005f;
                    point.x=point.x<.5f?Mathf.Clamp(point.x,margin,.5f-margin):Mathf.Clamp(point.x,.5f+margin,1-margin);
                    point.y=point.y<.5f?Mathf.Clamp(point.y,.09f,.425f):Mathf.Clamp(point.y,.59f,.925f);
                    attempt.positions[i]=point;
                }
                EndDrag();Refresh();Info();
                if(rejected)message.text="That area is locked.";
                else if(!edit && attempt.Correct())Check();
            });
            card.RegisterCallback<PointerCaptureOutEvent>(_=>{if(moving==i)moving=-1;});
        }
        Vector2 Point(Vector2 screen)
        {
            Vector2 v=field.WorldToLocal(screen);
            return new Vector2((v.x/field.contentRect.width-Tray)/(1-Tray),v.y/field.contentRect.height);
        }
        static Vector2 Clamp(Vector2 v)=>new Vector2(Mathf.Clamp(v.x,(W/2-Tray)/(1-Tray),1-W/2/(1-Tray)),Mathf.Clamp(v.y,H/2+.023f,1-H/2-.012f));
        void EndDrag()
        {
            int old=moving;moving=-1;
            if(old>=0)cards[old].ReleasePointer(pointer);
        }
        void Position(int i)
        {
            var pos=attempt.positions[i]=Clamp(attempt.positions[i]);
            Place(cards[i],X(pos.x)-W/2,pos.y-H/2,W,H);
        }
        void DrawLinks(MeshGenerationContext ctx)
        {
            var pen=ctx.painter2D;
            Vector2 Anchor(int i)=>Vector2.Scale(new Vector2(X(attempt.positions[i].x),attempt.positions[i].y)-new Vector2(0,H*.44f),strings.contentRect.size);
            pen.lineWidth=Mathf.Max(2,strings.contentRect.width*.003f);
            foreach(var l in attempt.links)
            {
                var a=Anchor(l.a);var b=Anchor(l.b);
                var mid=(a+b)*.5f+Vector2.down*(-.06f*Vector2.Distance(a,b));
                pen.strokeColor=C(Red);pen.BeginPath();pen.MoveTo(a);pen.QuadraticCurveTo(mid,b);pen.Stroke();
            }
        }
        public void Refresh()
        {
            for(int i=0;i<cards.Length;i++){Position(i);pins[i].MarkDirtyRepaint();}
            for(int i=0;i<strikes.Length;i++)strikes[i].visible=attempt.crossed.Contains(i);
            strings.MarkDirtyRepaint();Clock();
        }
        void Clock()
        {
            int sec=Mathf.CeilToInt(attempt.Remaining);
            time.text=$"{sec/60:00}:{sec%60:00}";
            time.style.color=C(sec<=10?"#FF8883":"#FFDC89");
        }
        void Info()
        {
            message.text=attempt.pin>=0?"Pick a second pin. Click the same pin to cancel.":
                edit?"Editing   /   Select a note to set its target":
                $"Place {data.required} clues   /   On board: {attempt.Placed}"+(data.checkNames?"   /   Check suspects":"")+
                (data.requireLinks?$"   /   Links: {attempt.links.Count}/{data.solution.Length}":"");
        }
        void ResetLayout()
        {
            EndDrag();
            for(int i=0;i<cards.Length;i++)attempt.positions[i]=data.notes[i].start;
            attempt.links.Clear();attempt.crossed.Clear();attempt.pin=-1;Refresh();
        }
        public void Tick(float dt)
        {
            if(edit||Frozen)return;
            if(attempt.Tick(dt))
            {
                EndDrag(); Refresh(); message.text="Time’s up! New attempt started.";
                if(night==3 && Timeout!=null){Frozen=true;Timeout();}
            }
            Clock();
        }
        public void Check()
        {
            if(Frozen)return;
            if(edit){solved?.Invoke(); message.text="Solution saved";return;}
            if(attempt.Correct()){Frozen=true;message.text="Case solved";solved?.Invoke();}
            else message.text="Something doesn’t fit yet. Try again.";
        }
    }
}
