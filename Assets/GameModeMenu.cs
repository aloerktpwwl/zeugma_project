using UnityEngine;
using UnityEngine.InputSystem;

// Select a mode before spawning the player and optional story quest.
public sealed class GameModeMenu : MonoBehaviour
{
    const float WorkshopDuration = 13f;
    const float RiverEnd = 19.5f;
    const float OpeningDuration = 38f;
    const float BridgeApproach = .55f;
    bool menuOpen = true;
    TravelerController openingPlayer;
    Camera openingCamera;
    ZeugmaOpeningWorkshop workshop;
    Vector3 bridgeCenter;
    float openingStarted;
    GUIStyle subtitleDialogue, skipStyle;
    GUIStyle titleStyle, subtitleStyle, buttonStyle, hintStyle;
    Texture2D dimTexture;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateMenu()
    {
        if (!GameObject.Find("Zeugma_Converted") || !Camera.main) return;
        new GameObject("Game Mode Menu").AddComponent<GameModeMenu>();
    }
    void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        dimTexture = new Texture2D(1, 1);
        dimTexture.SetPixel(0, 0, new Color(0.04f, 0.055f, 0.06f, 0.84f));
        dimTexture.Apply();
    }
    void SelectMode(bool story)
    {
        if (!menuOpen) return;
        var world = GameObject.Find("Zeugma_Converted");
        var bridge = world ? world.transform.Find("StoneBridge") : null;
        var bridgeRenderer = bridge ? bridge.GetComponent<Renderer>() : null;
        openingCamera = Camera.main;
        bool playOpening = story && openingCamera && bridgeRenderer;
        var player = TravelerController.CreatePlayer(playOpening);
        if (!player) return;

        menuOpen = false;
        if (playOpening)
        {
            bridgeCenter = bridgeRenderer.bounds.center;
            openingPlayer = player;
            openingStarted = Time.unscaledTime;
            SetOpeningView(0f);
        }
        else if (story)
        {
            InheritanceChestQuest.Create();
        }
    }

    void Update()
    {
        if (!openingPlayer) return;
        var keyboard = Keyboard.current;
        if (!openingCamera || Time.unscaledTime - openingStarted >= OpeningDuration ||
            keyboard?.spaceKey.wasPressedThisFrame == true)
        {
            FinishOpening();
        }
    }

    void LateUpdate()
    {
        if (openingPlayer && openingCamera)
            SetOpeningView(Time.unscaledTime - openingStarted);
    }

    void SetOpeningView(float elapsed)
    {
        if (elapsed < WorkshopDuration && openingPlayer.PoseidonRoom)
        {
            if (!workshop)
            {
                openingPlayer.PoseidonRoom.ExtinguishWorkshopLamp();
                workshop=ZeugmaOpeningWorkshop.Create(openingPlayer.PoseidonRoom);
            }
            workshop.SetView(openingCamera,elapsed);
            return;
        }
        EndWorkshop();
        if (elapsed < RiverEnd)
        {
            float riverTime=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(WorkshopDuration,RiverEnd,elapsed));
            Vector3 high=Vector3.Lerp(new Vector3(5.15f,6.4f,8.4f),new Vector3(5.5f,4.6f,4.6f),riverTime);
            Vector3 forks=new Vector3(5.9f,0f,15f);
            openingCamera.transform.SetPositionAndRotation(high,Quaternion.LookRotation(forks-high));
            return;
        }
        openingPlayer.GetFollowView(out var followPosition, out var followRotation);
        Vector3 forward = openingPlayer.transform.forward;
        Vector3 up = Vector3.up;
        Vector3 start = bridgeCenter + new Vector3(2.6f, 5.2f, 8.8f);
        Vector3 join = followPosition - forward * 4.1f + up * .96f;
        Vector3 tangent = forward * 1.45f - up * .30f;
        float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RiverEnd,OpeningDuration,elapsed));
        Vector3 position;
        if (t < BridgeApproach)
        {
            Vector3 firstControl = bridgeCenter + new Vector3(2.2f, 4.7f, 6.2f);
            position = Bezier(start, firstControl,
                              join - tangent * (BridgeApproach / (1f - BridgeApproach)),
                              join, t / BridgeApproach);
        }
        else
        {
            position = Bezier(join, join + tangent, followPosition - forward * .96f + up * .23f,
                              followPosition, (t - BridgeApproach) / (1f - BridgeApproach));
        }

        Vector3 city = bridgeCenter + new Vector3(-5.8f, .9f, -.85f);
        Vector3 character = openingPlayer.transform.position + up * .15f;
        Vector3 focus = Vector3.Lerp(city, character, Mathf.SmoothStep(0f, 1f, t));
        Quaternion look = Quaternion.LookRotation(focus - position);
        float handoff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, 1f, t));
        openingCamera.transform.SetPositionAndRotation(position, Quaternion.Slerp(look, followRotation, handoff));
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        Vector3 ab = Vector3.Lerp(a, b, t);
        Vector3 bc = Vector3.Lerp(b, c, t);
        Vector3 cd = Vector3.Lerp(c, d, t);
        return Vector3.Lerp(Vector3.Lerp(ab, bc, t), Vector3.Lerp(bc, cd, t), t);
    }
    void FinishOpening()
    {
        if (!openingPlayer) return;
        var player = openingPlayer;
        openingPlayer = null;
        EndWorkshop();
        if (openingCamera)
        {
            player.GetFollowView(out var followPosition, out var rotation);
            openingCamera.transform.SetPositionAndRotation(followPosition, rotation);
        }
        player.CompleteOpening();
        InheritanceChestQuest.Create();
    }

    void DrawOpening()
    {
        float elapsed = Time.unscaledTime - openingStarted;
        float bar = Mathf.Clamp(Screen.height * .105f, 44f, 88f);
        if (subtitleDialogue == null)
        {
            subtitleDialogue = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 17,
                wordWrap = true
            };
            subtitleDialogue.normal.textColor = Color.white;
            skipStyle = new GUIStyle(GUI.skin.button) { fontSize = 15, fontStyle = FontStyle.Bold };
        }
        Color previous = GUI.color;
        GUI.color = Color.black;
        float visibleBar = bar * Mathf.SmoothStep(0f, 1f, (OpeningDuration - elapsed) / .8f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, visibleBar), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0, Screen.height - visibleBar, Screen.width, visibleBar), Texture2D.whiteTexture);
        float fade = 1f - Mathf.Clamp01(elapsed / .7f);
        fade = Mathf.Max(fade, 1f-Mathf.Clamp01(Mathf.Abs(elapsed-WorkshopDuration)/1.2f));
        fade = Mathf.Max(fade, 1f-Mathf.Clamp01(Mathf.Abs(elapsed-RiverEnd)/.55f));
        if (fade > 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        }
        GUI.color = previous;
        string line=OpeningLine(elapsed);
        if (line != null)
            GUI.Label(new Rect(14,Screen.height-bar,Mathf.Max(100f,Screen.width-150f),bar),line,subtitleDialogue);
        if (GUI.Button(new Rect(Screen.width - 112f, Screen.height - bar * .5f - 17f, 94f, 34f),
                       "Skip", skipStyle))
        {
            FinishOpening();
        }
    }
    void OnGUI()
    {
        if (openingPlayer)
        {
            DrawOpening();
            return;
        }
        if (!menuOpen) return;
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            titleStyle.normal.textColor = Color.white;
            subtitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            subtitleStyle.normal.textColor = new Color(.87f, .87f, .82f);
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 19, fontStyle = FontStyle.Bold };
            hintStyle = new GUIStyle(subtitleStyle) { fontSize = 13 };
        }
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), dimTexture);
        float w = Mathf.Min(440f, Screen.width - 32f);
        float x = (Screen.width - w) * .5f;
        float y = Mathf.Max(10f, (Screen.height - 350f) * .5f);
        GUI.Label(new Rect(x, y, w, 50), "ZEUGMA", titleStyle);
        GUI.Label(new Rect(x, y + 52, w, 30), "Choose how you want to explore", subtitleStyle);
        if (GUI.Button(new Rect(x, y + 100, w, 55), "VIRTUAL TOUR", buttonStyle)) SelectMode(false);
        GUI.Label(new Rect(x, y + 159, w, 28), "Explore Zeugma freely, without story objectives.", hintStyle);
        if (GUI.Button(new Rect(x, y + 205, w, 55), "STORY MODE", buttonStyle)) SelectMode(true);
        GUI.Label(new Rect(x, y + 264, w, 46), "Follow your father's clues and search for the missing mosaic pieces.", hintStyle);
    }
    static string OpeningLine(float elapsed)
    {
        if (elapsed < 1f) return null;
        if (elapsed < 4.5f) return "My father spent years restoring the portrait of the Gypsy Girl.";
        if (elapsed < 8.3f) return "He found an order to ship her away before dawn.";
        if (elapsed < 11.2f) return "The men at his door had already accused him of stealing it.";
        if (elapsed < 13.9f) return null;
        if (elapsed < 19.5f) return "Before he vanished, two skiffs were seen where the river forks.";
        if (elapsed < 25.8f) return "By morning, all anyone could tell me was that he never came home.";
        if (elapsed < 33.8f) return "His last message came from his workshop in the House of Poseidon.";
        if (elapsed < 36.5f) return "I'm going back for the truth.";
        return null;
    }

    void EndWorkshop()
    {
        if (!workshop) return;
        workshop.End();
        workshop=null;
    }

    void OnDestroy()
    {
        EndWorkshop();
        if (dimTexture) Destroy(dimTexture);
    }
}
