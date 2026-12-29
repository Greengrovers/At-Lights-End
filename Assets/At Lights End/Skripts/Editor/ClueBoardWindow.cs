using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace AtLightsEnd.Editor
{
    public sealed class ClueBoardWindow : EditorWindow
    {
        [MenuItem("Tools/At Lights End/Clue Board")]
        public static void Open()=>GetWindow<ClueBoardWindow>("Clue Board");
        [SerializeField] int night=1,selected;
        bool test,done;
        Vector2 scroll;
        ClueBoardData data;
        ClueBoardView board;
        SerializedObject serialized;
        double last;
        string status;
        public void CreateGUI()
        {
            minSize=new Vector2(940,510);
            Undo.undoRedoPerformed-=Rebuild;
            Undo.undoRedoPerformed+=Rebuild;
            Rebuild();
        }
        void OnDisable(){ Undo.undoRedoPerformed-=Rebuild; serialized?.Dispose(); serialized=null; }
        void Update()
        {
            double now=EditorApplication.timeSinceStartup;
            if(test && !done && board!=null) board.Tick((float)(now-last));
            last=now;
        }
        void Rebuild()
        {
            rootVisualElement.Clear();
            serialized?.Dispose(); serialized=null;
            data=ClueBoardData.Load(night);
            if(!data){rootVisualElement.Add(new Label("Missing board asset"));return;}
            serialized=new SerializedObject(data);
            done=false;last=EditorApplication.timeSinceStartup;
            var top=new VisualElement();top.style.flexDirection=FlexDirection.Row;
            rootVisualElement.Add(top);
            void Tool(string title,System.Action action)=>top.Add(new Button(action){text=title});
            for(int i=1;i<=3;i++)
            {
                int n=i;
                Tool((n==night?"● ":"")+"Nacht "+n,()=>{night=n;test=false;selected=0;status="";Rebuild();});
            }
            Tool(test?"Bearbeiten":"Testen",()=>{test=!test;status="";Rebuild();});
            var launch=new Button(()=>{
                if(EditorApplication.isPlaying)
                {
                    var live=UnityEngine.Object.FindFirstObjectByType<ClueBoard>();
                    if(live && GameSceneContext.Current && GameSceneContext.Current.BoardTest)
                        live.GetComponent<UIDocument>().rootVisualElement.Q<ClueBoardView>()?.Tick(float.MaxValue);
                }
                else MainMenuPlayMode.StartBoard(night);
            });
            top.Add(launch);
            void UpdateLaunch()
            {
                bool playing=EditorApplication.isPlayingOrWillChangePlaymode;
                launch.text=playing?"Zeit ablaufen lassen":"▶ Nacht "+night+" im Play Mode";
                launch.SetEnabled(!playing || (ClueBoard.Open && GameSceneContext.Current && GameSceneContext.Current.BoardTest));
            }
            UpdateLaunch();
            launch.schedule.Execute(UpdateLaunch).Every(250);
            if(!test)
            {
                Tool("Startpositionen speichern",SaveLayout);
                Tool("Lösung laden",LoadAnswer);
                Tool("Asset anzeigen",()=>Selection.activeObject=data);
            }
            var body=new VisualElement();body.style.flexDirection=FlexDirection.Row;body.style.flexGrow=1;
            rootVisualElement.Add(body);
            var holder=new VisualElement();holder.style.flexGrow=1;holder.style.alignItems=Align.Center;holder.style.justifyContent=Justify.Center;
            body.Add(holder);
            board=new ClueBoardView(data,night,!test,()=>{if(test){done=true;status="Richtig!";}else SaveAnswer();});
            board.style.flexGrow=0;
            holder.Add(board);
            holder.RegisterCallback<GeometryChangedEvent>(e=>{
                float w=Mathf.Min(e.newRect.width,e.newRect.height*16/9);
                board.style.width=w;board.style.height=w*9/16;
            });
            board.Selected=i=>{selected=i;Repaint();};
            if(!test)
            {
                var panel=new IMGUIContainer(Details);
                panel.style.width=270;panel.style.flexShrink=0;
                body.Add(panel);
                LoadAnswer();
            }
            var info=new IMGUIContainer(()=>GUILayout.Label(status??""));
            info.style.height=24;rootVisualElement.Add(info);
        }
        void SaveLayout()
        {
            Undo.RecordObject(data,"Startpositionen speichern");
            for(int i=0;i<data.notes.Length;i++)data.notes[i].start=board.attempt.positions[i];
            Save("Startpositionen gespeichert");
        }
        void SaveAnswer()
        {
            Undo.RecordObject(data,"Lösung speichern");
            data.solution=board.attempt.links.ToArray();
            data.crossed=board.attempt.crossed.ToArray();
            Save("Verbindungen und Markierungen gespeichert");
        }
        void Save(string text)
        {
            EditorUtility.SetDirty(data); AssetDatabase.SaveAssetIfDirty(data); status=text; Repaint();
        }
        void LoadAnswer()
        {
            board.attempt.links.Clear();
            foreach(var l in data.solution)
                if(l.a>=0&&l.b>=0&&l.a<data.notes.Length&&l.b<data.notes.Length) board.attempt.links.Add(l);
            board.attempt.crossed.Clear(); board.attempt.crossed.UnionWith(data.crossed);
            board.attempt.pin=-1;board.Refresh();
        }
        void Details()
        {
            if(serialized==null||!data||test)return;
            serialized.Update();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("Nacht "+night,EditorStyles.boldLabel);
            void Field(string key,string title)=>EditorGUILayout.PropertyField(serialized.FindProperty(key),new GUIContent(title),true);
            Field("seconds","Zeit in Sekunden");
            Field("required","Richtige Hinweise");
            Field("openAreas","Offene Bereiche");
            Field("requireLinks","Fäden prüfen");
            Field("successThought","Bei Erfolg");
            if(night==3){Field("timeoutThought","Bei Zeitablauf");Field("cluebook","Cluebook");Field("readBook","Cluebook lesen");}
            Field("heading","Überschrift");
            Field("checkNames","Namen prüfen");
            EditorGUILayout.HelpBox("Pflichthinweise zählen zur Gesamtzahl. Ohne Haken ist die Notiz eine falsche Spur.",MessageType.Info);
            if(data.notes.Count(n=>n.Correct && data.openAreas.Contains(n.target))<data.required ||
                data.notes.Any(n=>n.mandatory && (!n.Correct || !data.openAreas.Contains(n.target))))
                EditorGUILayout.HelpBox("Nicht lösbar. Prüfe Anzahl, Pflichtnotizen und offene Bereiche.",MessageType.Warning);
            var notes=serialized.FindProperty("notes");
            if(notes.arraySize>0)
            {
                selected=Mathf.Clamp(selected,0,notes.arraySize-1);
                selected=EditorGUILayout.Popup("Notiz",selected,data.notes.Select((n,i)=>(i+1)+"  "+n.text).ToArray());
                var note=notes.GetArrayElementAtIndex(selected);
                EditorGUILayout.PropertyField(note.FindPropertyRelative("text"),GUIContent.none);
                EditorGUILayout.PropertyField(note.FindPropertyRelative("picture"),new GUIContent("Bild"));
                var area=note.FindPropertyRelative("target");
                var mandatory=note.FindPropertyRelative("mandatory");
                void PickArea()
                {
                    var first=data.openAreas.FirstOrDefault(a=>a!=ClueBoardData.Area.Decoy);
                    area.enumValueIndex=first==ClueBoardData.Area.Decoy?1:(int)first;
                }
                bool correct=EditorGUILayout.Toggle("Richtiger Hinweis",area.enumValueIndex!=0);
                if(!correct){area.enumValueIndex=0;mandatory.boolValue=false;}
                else if(area.enumValueIndex==0) PickArea();
                mandatory.boolValue=EditorGUILayout.Toggle("Verpflichtender Hinweis",mandatory.boolValue);
                if(mandatory.boolValue && area.enumValueIndex==0) PickArea();
                if(area.enumValueIndex!=0)
                    area.enumValueIndex=EditorGUILayout.Popup("Zielbereich",area.enumValueIndex-1,
                        new[]{"Oben links","Oben rechts","Unten links","Unten rechts"})+1;
                if(GUILayout.Button("Notiz entfernen"))
                {
                    int old=selected;
                    notes.DeleteArrayElementAtIndex(old);
                    var links=serialized.FindProperty("solution");
                    for(int i=links.arraySize-1;i>=0;i--)
                    {
                        var item=links.GetArrayElementAtIndex(i);
                        var a=item.FindPropertyRelative("a");var b=item.FindPropertyRelative("b");
                        if(a.intValue==old||b.intValue==old)links.DeleteArrayElementAtIndex(i);
                        else {if(a.intValue>old)a.intValue--;if(b.intValue>old)b.intValue--;}
                    }
                }
            }
            using (new EditorGUI.DisabledScope(notes.arraySize>=12))
            if(GUILayout.Button("+ Notiz"))
            {
                selected=notes.arraySize;notes.arraySize++;
                var n=notes.GetArrayElementAtIndex(selected);
                n.FindPropertyRelative("text").stringValue="New clue";
                n.FindPropertyRelative("picture").objectReferenceValue=null;
                n.FindPropertyRelative("target").enumValueIndex=0;
                n.FindPropertyRelative("mandatory").boolValue=false;
                n.FindPropertyRelative("start").vector2Value=ClueBoardView.Slot(selected);
            }
            Field("people","Verdächtige");
            EditorGUILayout.EndScrollView();
            if(serialized.ApplyModifiedProperties())
            {
                AssetDatabase.SaveAssetIfDirty(data);
                status="Gespeichert";
                if(!EditorGUIUtility.editingTextField)rootVisualElement.schedule.Execute(Rebuild);
                else pending=true;
            }
            if(pending&&!EditorGUIUtility.editingTextField){pending=false;rootVisualElement.schedule.Execute(Rebuild);}
        }
        bool pending;
    }
}
