#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

// 테스트 씬 전용. 씬 파일과 기존 스테이지 연결에는 기록하지 않는다.
[DefaultExecutionOrder(-1000)]
public sealed class TemporaryStoryPreview : MonoBehaviour
{
    static readonly string[] Entrances = { "01_Stage00", "05_Stage06", "10_Stage08", "15_Stage10", "20_Stage12", "25_Stage55" };
    static readonly string[] Films = { null, null, null, "F-window-to-pluto-v2.mp4", "E-chair-bars-v3.mp4", null, null, "H-pluto-moonlight-v3.mp4" };
    static readonly string[][] Lines = {
        new[]{"친구    야, 나 취직했다!", "용수    오. 축하한다. 잠깐만, 나 게임 중이야.", "친구    스터디 돈 다 냈는데 취소하면 위약금이래.", "친구    그냥 네가 가라. 너네 건물 옥상이야."},
        new[]{"그룹장    그때 왜 그렇게 하셨나요?", "본인의 생각은요?", "왜 그렇게 살아오셨습니까?", "다른 사람이 아닌 당신을 뽑을 이유는요?", "어떤 사람이 되고 싶습니까?"},
        new[]{"수연    한 번에 하나씩 물어봐 주실래요?", "용수    질문 순서 정리했어요. 파일 보냈습니다.", "희수    어? 제 질문도 있네요!", "수연    오늘은 끝까지 말했어요."},
        new[]{"용수    하다 보니 밤을 새웠는데…", "용수    왜 그렇게까지 했는지는 뭐라고 쓰지?"},
        new[]{"그룹장    오늘이 마지막 스터디네요.", "그룹장    개인 사정으로 카페도 정리하게 됐어요.", "그룹장    두 분 다 면접 잘 보고 오세요."},
        new[]{"이번 전형에 함께하지 못하게 되었습니다.", "수연    이번엔 잘한 줄 알았는데.", "용수    나도… 이제 그만할까 봐."},
        new[]{"그룹장    두 분, 잘 지내세요?", "수연    죄송해요. 답장이 늦었네요…", "용수    카페는 어떻게 됐어요?", "그룹장    영업은 끝냈어요. 그냥 제가 쓰려고요.", "그룹장    오늘 저녁에 별 보러 오실래요?"},
        new[]{"수연    또 해 봐도 되는 걸까요?", "용수    전 아직도 뭘 하고 싶은지 모르겠어요.", "그룹장    사실 저도 잘 몰라요. 그냥 일단 해 봤어요.", "그룹장    예전에 별 보는 게 꿈이었거든요.", "그룹장    그래서 아버지가 여길 꾸며 주셨어요.", "그룹장    전 명왕성이 제일 좋아요. 좀 겉도는 게…"}
    };
    static readonly string[] Support = {"잘하고 있어요", "이번엔 될 거야", "기대할게요", "고생했어요"};
    static readonly string[] Doubt = {"아직도?", "또 떨어졌네", "다들 기다리는데", "그래서 뭘 했지?"};
    static readonly Color Night = new Color(.055f,.065f,.135f), Paper = new Color(1,.91f,.72f), Blue = new Color(.29f,.75f,.93f);
    GameManager manager;
    Stage last;
    InputSystem controls;
    KeyState oldKeys;
    float oldScale, elapsed, filmTime;
    bool oldEnabled, running, autoEnding, failed;
    int part, seen;
    VideoPlayer player;
    Font font;
    GUIStyle style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= Install;
        SceneManager.sceneLoaded += Install;
    }

    static void Install(Scene scene, LoadSceneMode mode)
    {
        if (scene.path != "Assets/01.Scene/Sample_Scene_TestSH.unity") return;
        GameManager gm = null;
        Stage end = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (!gm) gm = root.GetComponentInChildren<GameManager>();
            foreach (var stage in root.GetComponentsInChildren<Stage>())
            {
                if (stage.name == "28_Stage74") end = stage;
            }
        }
        if (!gm || gm.GetComponent<TemporaryStoryPreview>()) return;
        var preview = gm.gameObject.AddComponent<TemporaryStoryPreview>();
        preview.manager = gm;
        preview.last = end;
        gm.initAction += preview.OnEnter;
        if (end) end.ExitEvent.AddListener(preview.Ending);
        preview.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/Galmuri11.ttf");
    }

    void OnEnter()
    {
        if (!manager.autoPlayStory || !manager.currentStage) return;
        int index = System.Array.IndexOf(Entrances,manager.currentStage.name);
        if (index >= 0 && (seen & (1 << index)) == 0)
        {
            seen |= 1 << index;
            Play(index);
        }
    }

    void Ending()
    {
        if (manager.autoPlayStory) Play(6);
    }

    void Play(int index)
    {
        if (!running)
        {
            controls = InputSystem.Instance;
            oldEnabled = controls.enabled;
            oldKeys = controls.keyState;
            oldScale = Time.timeScale;
            controls.keyState = KeyState.Pause;
            controls.enabled = false;
            Time.timeScale = 0;
            running = true;
        }
        autoEnding = index == 6;
        Begin(index);
    }

    void Begin(int index)
    {
        if (player) player.Stop();
        part = index;
        elapsed = filmTime = 0;
        failed = false;
        if (Films[index] == null) return;
        string path = Path.GetFullPath(Path.Combine(Application.dataPath,"../docs/game-design",Films[index]));
        if (!File.Exists(path)) { failed = true; return; }
        if (!player)
        {
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.renderMode = VideoRenderMode.APIOnly;
            player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            player.audioOutputMode = VideoAudioOutputMode.Direct;
            player.errorReceived += FilmError;
        }
        player.url = path;
        player.Prepare();
    }

    void FilmError(VideoPlayer source,string message)
    {
        failed = true;
        Debug.LogWarning("연출 영상 재생 실패: "+message);
    }

    void Finish()
    {
        if (autoEnding && part == 6) { Begin(7); return; }
        Restore();
    }

    void Restore()
    {
        if (!running) return;
        running = false;
        if (player) player.Stop();
        Time.timeScale = oldScale;
        if (controls)
        {
            controls.keyState = oldKeys;
            controls.enabled = oldEnabled;
        }
    }

    void OnDisable()
    {
        Restore();
        if (manager) manager.initAction -= OnEnter;
        if (last) last.ExitEvent.RemoveListener(Ending);
        if (player) { player.errorReceived -= FilmError; Destroy(player); }
    }

    float DialogueTime => Lines[part].Length * 2.35f;
    void Update()
    {
        if (Input.GetKey(KeyCode.LeftShift) && (running || (Time.timeScale > 0 && InputSystem.Instance.CanProcessGameplayInput)))
            for (int i=0;i<8;i++)
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))) { Play(i); return; }
        if (!running) return;
        if (Input.GetKeyDown(KeyCode.Return)) { Finish(); return; }
        elapsed += Time.unscaledDeltaTime;
        if (Films[part] == null)
        {
            float length = part switch { 1=>6f, 2=>9.4f, 5=>10f, 6=>DialogueTime+2f, _=>DialogueTime };
            if (elapsed >= length) Finish();
            return;
        }
        if (elapsed < DialogueTime) return;
        if (failed) { if (elapsed > DialogueTime+3) Finish(); return; }
        if (filmTime == 0)
        {
            if (!player.isPrepared) { if (elapsed > DialogueTime+5) failed=true; return; }
            player.Play();
        }
        filmTime += Time.unscaledDeltaTime;
        if ((filmTime>0.5f && !player.isPlaying && !player.isPaused) || filmTime>player.length+3) Finish();
    }

    void Box(float x,float y,float w,float h,Color color)
    {
        GUI.color=color;
        GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
    }
    void Label(string text,float x,float y,float w,float h,int size,Color color)
    {
        GUI.color=Color.white;
        style.normal.textColor=color;
        style.fontSize=size;
        GUI.Label(new Rect(x,y,w,h),text,style);
    }

    void OnGUI()
    {
        if (!running || Event.current.type != UnityEngine.EventType.Repaint) return;
        style ??= new GUIStyle(GUI.skin.label){font=font,alignment=TextAnchor.MiddleCenter};
        var matrix=GUI.matrix;
        var tint=GUI.color;
        int depth=GUI.depth;
        GUI.depth=-20000;
        Box(0,0,Screen.width,Screen.height,Color.black);
        float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
        GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1280*scale)/2,(Screen.height-720*scale)/2),Quaternion.identity,new Vector3(scale,scale,1));
        Box(0,0,1280,720,Night);
        if (filmTime>0 && !failed && player.texture)
        {
            GUI.color=Color.white;
            GUI.DrawTexture(new Rect(0,0,1280,720),player.texture,ScaleMode.ScaleToFit);
        }
        else if (failed && elapsed>=DialogueTime)
            Label("영상 준비 실패  ·  "+Films[part],0,300,1280,120,26,Paper);
        else if (part==1) Interview();
        else if (part==2) Calendar();
        else if (part==5) Cliff();
        else Conversation();
        GUI.matrix=matrix;
        GUI.color=tint;
        GUI.depth=depth;
    }

    void Conversation()
    {
        float time=elapsed;
        if (part==6)
        {
            time-=2;
            if (time<0)
            {
                for(int i=0;i<4;i++)
                {
                    float top= i*620-elapsed*690;
                    Box(470,top,340,600,new Color(.18f,.14f+i*.07f,.32f));
                    Label("▶",470,top+200,340,120,52,Paper);
                }
                return;
            }
        }
        string title=part switch {0=>"GAME  ▶     14시간째 플레이 중",3=>"자기소개서_진짜_마지막_최종",4=>"PLUTO     마지막 스터디",6=>"스터디 단체방",_=>"PLUTO     옥상"};
        Label(title,0,70,1280,70,31,Blue);
        int row=Mathf.Min((int)(time/2.35f),Lines[part].Length-1);
        for(int i=Mathf.Max(0,row-3);i<=row;i++)
        {
            float y=210+(i-Mathf.Max(0,row-3))*98;
            float x=Lines[part][i].StartsWith("용수")?290:160;
            Box(x,y,830,76,new Color(.15f,.19f,.3f));
            Label(Lines[part][i],x,y,830,76,26,i==row?Paper:Color.white);
        }
    }

    void Interview()
    {
        if (elapsed>5.1f) { Box(0,0,1280,720,Color.black); return; }
        Label("사전 모의면접",0,85,1280,60,25,Blue);
        int count=1+(int)(Mathf.Pow(Mathf.Max(0,elapsed-1.4f),2)*2);
        for(int i=0;i<count;i++)
        {
            float x=i==0?285:(i*347)%830-140;
            float y=i==0?283:(i*157)%680-35;
            Box(x,y,710,91,i%2==0?Paper:Blue);
            Label(Lines[1][i%5],x,y,710,91,29,Night);
        }
        float fall=Mathf.SmoothStep(0,145,(elapsed-4)/.85f);
        Box(540,462,200,230,new Color(.32f,.42f,.55f,.7f));
        Box(614,483+fall,52,51,Night);
        Box(604,540+fall,72,105,Night);
        if (elapsed>4.25f) Box(0,0,1280,720,new Color(1,1,1,Mathf.Clamp01((elapsed-4.25f)/.75f)));
    }

    void Calendar()
    {
        Box(0,0,1280,720,new Color(.35f,.20f,.15f));
        int day=Mathf.Min(3,(int)(elapsed/2.35f));
        for(int i=0;i<=day;i++)
        {
            float x=i%2==0?95:930,y=i<2?85:400;
            Box(x,y,245,204,Paper);
            Label(i%2==0?"예상 질문":"면접 피드백",x,y+15,245,45,22,Night);
            for(int k=0;k<4;k++) Box(x+29,y+80+22*k,180-20*k,4,Night);
        }
        float height=155*Mathf.Abs(Mathf.Cos(Mathf.Min(1,elapsed%2.35f/.5f)*Mathf.PI));
        Box(429,186,422,320,Paper);
        Label("STUDY   /   D-DAY",429,195,422,78,26,Night);
        Box(455,368-height/2,370,height,Night);
        if(height>55) Label("D - "+(28-7*day),455,295,370,146,72,Paper);
        Label(Lines[2][day],0,620,1280,70,29,Paper);
    }

    void Cliff()
    {
        float zoom=Mathf.SmoothStep(1.95f,.71f,(elapsed-2)/4);
        bool flash=elapsed>=6;
        Box(0,0,1280,720,flash?new Color(.82f,.06f,.09f):Night);
        for(int i=0;i<85;i++) Box(i*137%1280,(i*59+elapsed*330)%720,2,19,new Color(1,1,1,.23f));
        for(int side=-1;side<=1;side+=2)
        {
            float edge=640+side*94*zoom;
            for(int row=0;row<10;row++)
            for(int col=0;col<5;col++)
            {
                float x=edge+side*(col*216+row*22)*zoom-(side<0?216*zoom:0);
                float y=343+row*58*zoom;
                int k=(row+col+(side<0?0:1))%4;
                Box(x,y,216*zoom,58*zoom,flash?Color.black:Paper);
                if(col==0 && row<4)Label((flash?Doubt:Support)[k],x,y,216*zoom,58*zoom,(int)(21*zoom),flash?Color.red:Night);
            }
            float center=edge+side*41*zoom;
            Box(center-14*zoom,343-83*zoom,28*zoom,28*zoom,Color.black);
            Box(center-18*zoom,343-54*zoom,36*zoom,54*zoom,Color.black);
        }
        Label(Lines[5][elapsed<3?0:elapsed<7?1:2],0,92,1280,80,34,Color.white);
    }
}
#endif
