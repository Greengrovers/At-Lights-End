using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace AtLightsEnd
{
    public sealed class ClueBoard : MonoBehaviour
    {
        ClueBoardView view;
        ClueBoardData config;
        bool timedOut;
        Action proceed;
        public static bool Open { get; private set; }
        static readonly ClueAttempt[] history=new ClueAttempt[4];
        internal static void ClearHistory()=>Array.Clear(history,0,history.Length);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()=>Open=false;

        public static void Show(Action next)
        {
            if(Open)return;
            var data=ClueBoardData.Load(PlayerSession.Day);
            var settings=Resources.Load<PanelSettings>("ClueBoard/BoardPanel");
            if(!data||!settings)
            {
                Debug.LogError("Missing ClueBoard configuration for night "+PlayerSession.Day);
                return;
            }
            var go=new GameObject("Clue Board");
            var board=go.AddComponent<ClueBoard>();
            var document=go.AddComponent<UIDocument>();
            document.panelSettings=settings;
            board.proceed=next;
            board.config=data;
            board.view=new ClueBoardView(data,PlayerSession.Day,false,board.Finish);
            for(int i=1;i<PlayerSession.Day;i++)
                if(history[i]!=null) board.view.AddHistory(history[i]);
            board.view.Timeout=()=>{board.timedOut=true;board.Finish();};
            document.rootVisualElement.Add(board.view);
            Open=true;
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        }
        void Update()=>view.Tick(Time.unscaledDeltaTime);
        void Finish()
        {
            // Complete the pointer event before changing scenes.
            Invoke(nameof(Continue),.4f);
        }
        void Continue()
        {
            var next=proceed;
            Open=false;
            gameObject.SetActive(false);
            Destroy(gameObject);
            var context=GameSceneContext.Current;
            if (timedOut) context.Navigation.ReturnForCluebook(config,next);
            else
            {
                history[PlayerSession.Day]=view.attempt;
                context.BoardThought(config.successThought,next);
            }
        }
        void OnDestroy()=>Open=false;
    }
}
