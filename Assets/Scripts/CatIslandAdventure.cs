using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CatIslandAdventure : MonoBehaviour
{
    readonly string[] islandNames = { "Aegean Cove", "Cypress Ridge", "The Golden Strait" };
    readonly string[] clues = { "Silver fish scale", "Blue kitten ribbon", "Brass ferry token" };
    readonly string[] notes = {
        "The fisherman saw a little cat carried east on a blue-sailed boat.",
        "Your kitten's ribbon! Tiny pawprints lead toward the great strait.",
        "The ferry token bears the old city bazaar mark. Your kitten is close!"
    };
    const float IslandSpacing = 90f;
    CharacterController player; Transform model; Camera cam; Material white, blue, roof, grass, sand, stone, glow, ginger, sea;
    Transform boat; bool boating, firstPerson; float boatSpeed, moveSpeed, moveYaw, vy, yaw, pitch=18, noteUntil; Vector3 planarVelocity; string note; bool won;
    GameObject reunion; int island, found;
    readonly System.Collections.Generic.List<IslandPickup> pickups = new System.Collections.Generic.List<IslandPickup>();
    int littleItems;
    Texture2D mapIsland, mapDot;
    RectTransform mapArea; Image playerMapMarker, boatMapMarker;
    readonly System.Collections.Generic.List<Image> clueMapMarkers = new System.Collections.Generic.List<Image>();
    readonly System.Collections.Generic.List<Image> pickupMapMarkers = new System.Collections.Generic.List<Image>();
    Vector3 lastSafePosition;
    void Start(){
        white=Mat("Plaster",new Color(.94f,.88f,.73f));blue=Mat("Harbor blue",new Color(.05f,.3f,.57f));roof=Mat("Terracotta",new Color(.65f,.22f,.13f));grass=Mat("Scrub",new Color(.24f,.4f,.22f));sand=Mat("Limestone",new Color(.78f,.65f,.44f));stone=Mat("Stone",new Color(.48f,.42f,.33f));glow=Mat("Clue glow",new Color(1,.68f,.08f),true);ginger=Mat("Ginger fur",new Color(.82f,.38f,.12f));sea=Mat("Aegean Sea",new Color(.03f,.3f,.48f));
        RenderSettings.ambientLight=new Color(.7f,.7f,.72f);RenderSettings.fog=true;RenderSettings.fogColor=new Color(.54f,.72f,.79f);RenderSettings.fogDensity=.003f;
        Light l=FindObjectOfType<Light>();if(!l){var sun=new GameObject("Mediterranean Sun");l=sun.AddComponent<Light>();}l.type=LightType.Directional;l.intensity=1.25f;l.transform.rotation=Quaternion.Euler(48,-32,0);
        Make("Sea",PrimitiveType.Plane,new Vector3(90,-1.5f,0),new Vector3(260,1,180),sea,false);
        for(int i=0;i<3;i++){Vector3 c=new Vector3(i*IslandSpacing,0,0);Make("Island | "+islandNames[i],PrimitiveType.Cylinder,c+Vector3.down*.63f,new Vector3(82,.63f,82),sand,true);Make("Scrubland",PrimitiveType.Cylinder,c,new Vector3(76,.21f,76),grass,true);Houses(c,i);GameObject orb=Make("Clue | "+clues[i],PrimitiveType.Sphere,c+new Vector3(i==0?4:0,.58f,i==1?-2:3),Vector3.one*.75f,glow,false);orb.AddComponent<AdventureClue>().Setup(this,i);}
        BuildDockAndBoat();
        Make("Fisherman",PrimitiveType.Capsule,new Vector3(37,.9f,-3),new Vector3(.8f,.9f,.8f),blue,true);Make("Fisherman's hat",PrimitiveType.Cylinder,new Vector3(37,1.88f,-3),new Vector3(.8f,.16f,.8f),white,true);
        Make("Bazaar skyline",PrimitiveType.Cube,new Vector3(182,2,-6),new Vector3(10,4,5),stone,true);Make("Bazaar dome",PrimitiveType.Sphere,new Vector3(182,4.2f,-6),new Vector3(3,1.2f,3),roof,true);for(int k=0;k<3;k++){Vector3 tower=new Vector3(179+k*3.4f,4.5f,-8.5f);Make("Old city minaret",PrimitiveType.Cylinder,tower,new Vector3(.22f,4.5f,.22f),white,true);Make("Minaret cap",PrimitiveType.Sphere,tower+Vector3.up*4.6f,new Vector3(.4f,.55f,.4f),roof,true);}
        reunion=Make("Your kitten",PrimitiveType.Sphere,new Vector3(183,.55f,4),new Vector3(.8f,.6f,.9f),Mat("Kitten gold fur",new Color(.95f,.7f,.35f)),true);reunion.SetActive(false);
        var p=new GameObject("Player Cat");p.transform.position=new Vector3(37,.22f,0);player=p.AddComponent<CharacterController>();player.height=1.1f;player.radius=.34f;player.center=new Vector3(0,.55f,0);player.stepOffset=.3f;player.slopeLimit=48f;
        model=new GameObject("Ginger cat").transform;model.SetParent(p.transform,false);Part(PrimitiveType.Sphere,new Vector3(0,.55f,0),new Vector3(.9f,.55f,1.2f),ginger);Part(PrimitiveType.Sphere,new Vector3(0,.98f,.46f),new Vector3(.7f,.65f,.7f),ginger);Part(PrimitiveType.Sphere,new Vector3(-.23f,1.36f,.42f),new Vector3(.24f,.4f,.24f),ginger);Part(PrimitiveType.Sphere,new Vector3(.23f,1.36f,.42f),new Vector3(.24f,.4f,.24f),ginger);Part(PrimitiveType.Capsule,new Vector3(0,.75f,-.78f),new Vector3(.16f,.75f,.16f),ginger);
        cam=Camera.main;if(!cam){var cg=new GameObject("Adventure Camera");cam=cg.AddComponent<Camera>();cg.AddComponent<AudioListener>();}cam.fieldOfView=65;PawtosArtPass.Apply();CreateCollectibles();CreateMapTextures();CreateMapCanvas();lastSafePosition=p.transform.position;Say("You were sharing fish with a local fisherman when a squall swept your kitten toward the great city across the strait. Find the trail!",10);
    }
    void BuildDockAndBoat(){
        for(int i=0;i<6;i++)Make("Cove dock plank",PrimitiveType.Cube,new Vector3(37.7f+i*.85f,.27f,0),new Vector3(.78f,.12f,3.4f),stone,true);
        boat=new GameObject("Player Sailing Skiff").transform;boat.position=new Vector3(43,.56f,0);boat.rotation=Quaternion.Euler(0,90,0);
        Rigidbody boatBody=boat.gameObject.AddComponent<Rigidbody>();boatBody.isKinematic=true;boatBody.useGravity=false;boatBody.interpolation=RigidbodyInterpolation.Interpolate;
        GameObject hull=Make("Skiff hull",PrimitiveType.Cube,boat.position,new Vector3(2.2f,.7f,5f),blue,true);hull.transform.SetParent(boat,false);hull.transform.localPosition=Vector3.zero;hull.transform.localScale=new Vector3(2.2f,.7f,5f);
        GameObject bow=Make("Rounded skiff bow",PrimitiveType.Sphere,boat.position+new Vector3(0,-.08f,1.8f),new Vector3(1.6f,.58f,1.8f),blue,false);bow.transform.SetParent(boat,false);bow.transform.localPosition=new Vector3(0,-.08f,1.8f);bow.transform.localScale=new Vector3(1.6f,.58f,1.8f);
        GameObject mast=Make("Boat mast",PrimitiveType.Cylinder,boat.position+Vector3.up*1.55f,new Vector3(.11f,2.6f,.11f),stone,false);mast.transform.SetParent(boat,false);mast.transform.localPosition=Vector3.up*1.55f;
        GameObject sail=Make("Sail",PrimitiveType.Cube,boat.position+new Vector3(0,1.8f,.42f),new Vector3(.12f,1.65f,1.35f),white,false);sail.transform.SetParent(boat,false);sail.transform.localPosition=new Vector3(0,1.8f,.42f);
        GameObject bench=Make("Boat bench",PrimitiveType.Cube,boat.position+new Vector3(0,.35f,-.25f),new Vector3(1.8f,.16f,.55f),stone,false);bench.transform.SetParent(boat,false);bench.transform.localPosition=new Vector3(0,.35f,-.25f);
    }
    void CreateCollectibles(){
        Color[] colors={new Color(.23f,.9f,.84f),new Color(.96f,.8f,.48f),new Color(.75f,.35f,.86f),new Color(.92f,.45f,.15f)};
        string[] names={"Sea glass","Moon shell","Island feather","Fish treat"};
        for(int islandIndex=0;islandIndex<3;islandIndex++)for(int i=0;i<10;i++){
            float angle=(i*137.5f+islandIndex*49f)*Mathf.Deg2Rad;float radius=10f+(i%5)*5f;
            Vector3 p=new Vector3(islandIndex*IslandSpacing+Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);p.y=PawtosArtPass.SampleTerrainHeight(p,islandIndex)+.22f;
            GameObject item=Make(names[i%names.Length],PrimitiveType.Sphere,p,new Vector3(.28f,.22f,.28f),Mat(names[i%names.Length],colors[i%colors.Length],true),false);
            item.AddComponent<IslandPickup>().Setup(this,names[i%names.Length]);
            GameObject glint=Make("Pickup sparkle",PrimitiveType.Sphere,p+Vector3.up*.21f,Vector3.one*.09f,glow,false);glint.transform.SetParent(item.transform,true);
            pickups.Add(item.GetComponent<IslandPickup>());
        }
    }
    void CreateMapTextures(){
        mapIsland=new Texture2D(64,64,TextureFormat.RGBA32,false);mapDot=new Texture2D(16,16,TextureFormat.RGBA32,false);
        for(int y=0;y<64;y++)for(int x=0;x<64;x++){float d=Vector2.Distance(new Vector2(x,y),new Vector2(31.5f,31.5f));mapIsland.SetPixel(x,y,d<30?new Color(.35f,.54f,.30f,1):new Color(0,0,0,0));}
        for(int y=0;y<16;y++)for(int x=0;x<16;x++){float d=Vector2.Distance(new Vector2(x,y),new Vector2(7.5f,7.5f));mapDot.SetPixel(x,y,d<6.5f?Color.white:new Color(1,1,1,0));}
        mapIsland.Apply();mapDot.Apply();
    }
    void CreateMapCanvas(){
        GameObject canvasObject=new GameObject("Always visible island map",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        Canvas canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=100;
        CanvasScaler scaler=canvasObject.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=.5f;
        GameObject panelObject=new GameObject("Map panel",typeof(RectTransform),typeof(Image));panelObject.transform.SetParent(canvasObject.transform,false);
        RectTransform panel=panelObject.GetComponent<RectTransform>();panel.anchorMin=new Vector2(1,1);panel.anchorMax=new Vector2(1,1);panel.pivot=new Vector2(1,1);panel.anchoredPosition=new Vector2(-20,-20);panel.sizeDelta=new Vector2(310,245);
        panelObject.GetComponent<Image>().color=new Color(.035f,.08f,.095f,.94f);
        Text title=MakeMapText(panel,"ISLAND CHART",new Vector2(0,104),new Vector2(280,28),18);title.fontStyle=FontStyle.Bold;title.color=new Color(.98f,.9f,.68f);
        GameObject areaObject=new GameObject("Map water and islands",typeof(RectTransform),typeof(Image));areaObject.transform.SetParent(panel,false);
        mapArea=areaObject.GetComponent<RectTransform>();mapArea.anchorMin=new Vector2(.5f,.5f);mapArea.anchorMax=new Vector2(.5f,.5f);mapArea.pivot=new Vector2(.5f,.5f);mapArea.anchoredPosition=new Vector2(0,-4);mapArea.sizeDelta=new Vector2(282,180);
        areaObject.GetComponent<Image>().color=new Color(.035f,.22f,.32f,1);
        Sprite islandSprite=Sprite.Create(mapIsland,new Rect(0,0,mapIsland.width,mapIsland.height),new Vector2(.5f,.5f),100);
        Sprite dotSprite=Sprite.Create(mapDot,new Rect(0,0,mapDot.width,mapDot.height),new Vector2(.5f,.5f),100);
        Color[] landColors={new Color(.80f,.72f,.50f),new Color(.39f,.61f,.33f),new Color(.82f,.70f,.49f)};
        string[] labels={"AEGEAN COVE","CYPRESS FOREST","GOLDEN STRAIT"};
        for(int i=0;i<3;i++){
            Vector3 world=new Vector3(i*IslandSpacing,0,0);NewMapImage(mapArea,"Island silhouette",islandSprite,landColors[i],new Vector2(78,78),MapLocal(world));
            Text label=MakeMapText(mapArea,labels[i],MapLocal(world)+new Vector2(0,-49),new Vector2(100,16),9);label.color=new Color(.97f,.92f,.76f);
            Image clue=NewMapImage(mapArea,"Unfound clue",dotSprite,new Color(1f,.62f,.08f),new Vector2(12,12),MapLocal(world+new Vector3(i==0?4:0,0,i==1?-2:3)));clueMapMarkers.Add(clue);
        }
        playerMapMarker=NewMapImage(mapArea,"Cat position",dotSprite,new Color(1f,.36f,.17f),new Vector2(15,15),MapLocal(player.transform.position));
        boatMapMarker=NewMapImage(mapArea,"Skiff position",dotSprite,new Color(1f,.83f,.23f),new Vector2(13,13),MapLocal(boat.position));
        for(int i=0;i<pickups.Count;i++)pickupMapMarkers.Add(NewMapImage(mapArea,"Keepsake location",dotSprite,new Color(.35f,.94f,.91f),new Vector2(6,6),MapLocal(pickups[i].transform.position)));
        MakeMapText(panel,"CAT  •  SKIFF  •  CLUES  •  KEEPSAKES",new Vector2(0,-110),new Vector2(290,18),10);
        UpdateMapMarkers();
    }
    Text MakeMapText(Transform parent,string value,Vector2 position,Vector2 size,int fontSize){
        GameObject go=new GameObject("Map label",typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);
        RectTransform rect=go.GetComponent<RectTransform>();rect.anchorMin=new Vector2(.5f,.5f);rect.anchorMax=new Vector2(.5f,.5f);rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition=position;rect.sizeDelta=size;
        Text text=go.GetComponent<Text>();text.text=value;text.font=Resources.GetBuiltinResource<Font>("Arial.ttf");if(!text.font)text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=fontSize;text.alignment=TextAnchor.MiddleCenter;text.color=Color.white;text.raycastTarget=false;return text;
    }
    Image NewMapImage(Transform parent,string name,Sprite sprite,Color color,Vector2 size,Vector2 position){
        GameObject go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
        RectTransform rect=go.GetComponent<RectTransform>();rect.anchorMin=new Vector2(.5f,.5f);rect.anchorMax=new Vector2(.5f,.5f);rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition=position;rect.sizeDelta=size;
        Image image=go.GetComponent<Image>();image.sprite=sprite;image.color=color;image.raycastTarget=false;return image;
    }
    Vector2 MapLocal(Vector3 world){float x=Mathf.InverseLerp(-50,230,world.x)*mapArea.sizeDelta.x-mapArea.sizeDelta.x*.5f;float y=Mathf.InverseLerp(-90,90,world.z)*mapArea.sizeDelta.y-mapArea.sizeDelta.y*.5f;return new Vector2(x,y);}
    void UpdateMapMarkers(){
        if(!mapArea||!playerMapMarker)return;
        playerMapMarker.rectTransform.anchoredPosition=MapLocal(player.transform.position);
        boatMapMarker.rectTransform.anchoredPosition=MapLocal(boat.position);
        for(int i=0;i<clueMapMarkers.Count;i++)clueMapMarkers[i].enabled=i>=found;
        for(int i=0;i<pickupMapMarkers.Count;i++){IslandPickup pickup=pickups[i];pickupMapMarkers[i].enabled=pickup&&pickup.gameObject.activeInHierarchy;if(pickup)pickupMapMarkers[i].rectTransform.anchoredPosition=MapLocal(pickup.transform.position);}
    }
    Material Mat(string n,Color c,bool emission=false){var m=new Material(Shader.Find("Standard")){name=n,color=c};if(emission){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*1.5f);}return m;}
    void Houses(Vector3 c,int i){for(int j=0;j<4;j++){float a=(i*41+j*83)*Mathf.Deg2Rad;Vector3 p=c+new Vector3(Mathf.Cos(a)*7,0,Mathf.Sin(a)*7);Make("Island house",PrimitiveType.Cube,p+Vector3.up*1.1f,new Vector3(3.2f,2.2f,2.8f),white,true);Make("Tile roof",PrimitiveType.Cube,p+Vector3.up*2.35f,new Vector3(3.5f,.4f,3.1f),roof,true);Make("Blue door",PrimitiveType.Cube,p+new Vector3(0,.65f,-1.42f),new Vector3(.65f,1.3f,.08f),blue,true);}for(int t=0;t<3;t++)Make("Cypress",PrimitiveType.Capsule,c+new Vector3(5+t*1.3f,1.4f,-7),new Vector3(.45f,2.8f,.45f),grass,true);}
    GameObject Make(string n,PrimitiveType type,Vector3 p,Vector3 s,Material m,bool solid){var o=GameObject.CreatePrimitive(type);o.name=n;o.transform.position=p;o.transform.localScale=s;o.GetComponent<Renderer>().material=m;if(!solid)o.GetComponent<Collider>().enabled=false;return o;}
    void Part(PrimitiveType t,Vector3 pos,Vector3 scale,Material m){var o=GameObject.CreatePrimitive(t);o.transform.SetParent(model,false);o.transform.localPosition=pos;o.transform.localScale=scale;o.GetComponent<Renderer>().material=m;o.GetComponent<Collider>().enabled=false;}
    void LateUpdate(){
        if(!player||!cam)return;
        yaw+=Input.GetAxis("Mouse X")*2.0f;pitch=Mathf.Clamp(pitch-Input.GetAxis("Mouse Y")*1.05f,8,42);
        Vector3 target=player.transform.position+Vector3.up*(firstPerson?1.18f:1.05f);
        if(firstPerson){cam.transform.position=target;cam.transform.rotation=Quaternion.Euler(pitch,yaw,0);return;}
        Quaternion r=Quaternion.Euler(pitch,yaw,0);Vector3 desired=target+r*new Vector3(0,1.8f,-6.4f);
        cam.transform.position=Vector3.Lerp(cam.transform.position,desired,10f*Time.deltaTime);cam.transform.LookAt(target);
    }
    void Update(){
        if(!player)return;
        if(Input.GetKeyDown(KeyCode.V))ToggleView();
        if(Input.GetKeyDown(KeyCode.F))BoardOrLeaveBoat();
        if(boating){DriveBoat();UpdateMapMarkers();return;}
        if(won){if(Input.GetKeyDown(KeyCode.R))SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);return;}
        Vector3 f=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up).normalized;Vector3 r=Vector3.ProjectOnPlane(cam.transform.right,Vector3.up).normalized;
        Vector3 input=(f*Input.GetAxisRaw("Vertical")+r*Input.GetAxisRaw("Horizontal")).normalized;
        Vector3 targetVelocity=input*4.1f;float response=input.sqrMagnitude>.01f?20f:26f;planarVelocity=Vector3.MoveTowards(planarVelocity,targetVelocity,response*Time.deltaTime);
        if(player.isGrounded){vy=-2f;if(Input.GetButtonDown("Jump"))vy=5.4f;}else vy-=17f*Time.deltaTime;
        player.Move((planarVelocity+Vector3.up*vy)*Time.deltaTime);
        if(input.sqrMagnitude>.01f){Quaternion face=Quaternion.LookRotation(input,Vector3.up);model.rotation=Quaternion.Slerp(model.rotation,face,14f*Time.deltaTime);}
        if(Input.GetKeyDown(KeyCode.E))Interact();
        CollectNearbyPickups();
        if(player.isGrounded&&player.transform.position.y>-.1f)lastSafePosition=player.transform.position;
        if(player.transform.position.y<-.5f)RespawnFromWater();
        UpdateMapMarkers();
    }
    void RespawnFromWater(){
        Vector3 safe=lastSafePosition;
        player.enabled=false;player.transform.SetParent(null,true);player.transform.position=safe;
        planarVelocity=Vector3.zero;vy=0;Physics.SyncTransforms();player.enabled=true;
        Show("You paddled back to the last safe shore.",3f);
    }
    void ToggleView(){
        firstPerson=!firstPerson;Transform detailed=model.Find("Detailed ginger tabby");
        if(detailed)foreach(Renderer rend in detailed.GetComponentsInChildren<Renderer>())rend.enabled=!firstPerson;
        Show("View: "+(firstPerson?"first person":"third person")+"  (V toggles)",2.5f);
    }
    void BoardOrLeaveBoat(){
        if(!boat)return;
        if(!boating){
            Vector2 delta=new Vector2(player.transform.position.x-boat.position.x,player.transform.position.z-boat.position.z);
            if(delta.magnitude>5f){Show("Walk to the skiff and press F to board.",3f);return;}
            boat.position=new Vector3(boat.position.x,-.8f,boat.position.z);boatSpeed=0;
            player.transform.SetParent(boat,true);player.transform.position=boat.position+boat.forward*-.3f+Vector3.up*.55f;player.enabled=false;boating=true;
            Show("Skiff controls: W/S sail, A/D steer. Press F near shore to land.",5f);return;
        }
        int nearest=Mathf.Clamp(Mathf.RoundToInt(boat.position.x/IslandSpacing),0,2);Vector3 center=new Vector3(nearest*IslandSpacing,0,0);
        Vector2 radial=new Vector2(boat.position.x-center.x,boat.position.z-center.z);
        if(radial.magnitude>44.5f){Show("Sail closer to an island shore before leaving the skiff.",3f);return;}
        Vector2 dir=radial.sqrMagnitude>.01f?radial.normalized:Vector2.left;
        player.transform.SetParent(null,true);player.enabled=false;player.transform.position=new Vector3(center.x+dir.x*36.5f,.22f,center.z+dir.y*36.5f);Physics.SyncTransforms();player.enabled=true;planarVelocity=Vector3.zero;vy=0;boating=false;lastSafePosition=player.transform.position;
        Show("You came ashore on "+islandNames[nearest]+".",3f);
    }
    void DriveBoat(){
        float steer=Input.GetAxisRaw("Horizontal"),throttle=Input.GetAxisRaw("Vertical");
        boat.Rotate(0,steer*55f*Time.deltaTime,0);
        boatSpeed=Mathf.MoveTowards(boatSpeed,throttle*8.5f,3.2f*Time.deltaTime);
        boat.position+=boat.forward*boatSpeed*Time.deltaTime;
        boat.position=new Vector3(boat.position.x,-.8f+Mathf.Sin(Time.time*2.1f)*.07f,boat.position.z);
        Physics.SyncTransforms();
    }
    void CollectNearbyPickups(){
        Vector3 pos=player.transform.position;
        foreach(IslandPickup pickup in pickups)if(pickup&&pickup.gameObject.activeInHierarchy&&Vector3.Distance(pos,pickup.transform.position)<1.35f)pickup.Collect();
    }
    void Interact(){AdventureClue best=null;float d=3f;foreach(var c in FindObjectsOfType<AdventureClue>())if(c&&c.gameObject.activeInHierarchy&&Vector3.Distance(player.transform.position,c.transform.position)<d){best=c;d=Vector3.Distance(player.transform.position,c.transform.position);}if(best){best.Collect();return;}Vector2 p=new Vector2(player.transform.position.x,player.transform.position.z);if(Vector2.Distance(p,new Vector2(37,-3))<4f){Say("Fisherman: 'A squall took your little one toward the blue domes. Take the skiff and follow the old ferry route!'",6);return;}if(found==3&&Vector2.Distance(p,new Vector2(183,4))<4f){won=true;Say("You found your kitten! Together you watch lanterns glitter over the Golden Strait. Press R to play again.",30);}}
    public void Collect(AdventureClue clue,int i){if(i!=island){Say("Follow the island trail to this clue.",3);return;}clue.gameObject.SetActive(false);found++;if(found<3){island++;Say(clues[i]+" found! "+notes[i]+" Next island: "+islandNames[island]+". Sail to the next shore.",7);}else{reunion.SetActive(true);Say(clues[i]+" found! "+notes[i]+" Head to the harbor and press E to call your kitten!",8);}}
    public void PickupCollected(string itemName){littleItems++;Say("Collected "+itemName+"  |  Island keepsakes: "+littleItems,2.5f);}
    void Say(string s,float seconds){note=s;noteUntil=Time.time+seconds;}
    void Show(string s,float seconds){Say(s,seconds);}
    void OnGUI(){GUI.color=new Color(.03f,.08f,.10f,.78f);GUI.Box(new Rect(18,18,390,138),GUIContent.none);GUI.color=new Color(.98f,.93f,.81f);GUI.Label(new Rect(32,27,360,28),"PAWTOS  |  THE AEGEAN TRAIL",new GUIStyle(GUI.skin.label){fontSize=17,fontStyle=FontStyle.Bold});GUI.Label(new Rect(32,58,360,24),"Island: "+islandNames[Mathf.Min(island,2)]+"     Clues: "+found+" / 3");GUI.Label(new Rect(32,84,360,24),"Keepsakes: "+littleItems+"     View: "+(firstPerson?"First person":"Third person"));GUI.Label(new Rect(32,110,360,24),boating?"Boat: W/S sail  A/D steer  F land":"WASD move  Space jump  V view  F boat  E interact");if(Time.time<noteUntil){GUI.color=new Color(.03f,.08f,.10f,.82f);GUI.Box(new Rect(Screen.width*.14f,Screen.height-96,Screen.width*.72f,72),GUIContent.none);GUI.color=new Color(.98f,.94f,.81f);GUI.Label(new Rect(Screen.width*.17f,Screen.height-88,Screen.width*.66f,58),note,new GUIStyle(GUI.skin.label){fontSize=16,wordWrap=true,alignment=TextAnchor.MiddleCenter});}}
    void DrawMinimap(){
        Rect panel=new Rect(Screen.width-236,18,218,168);GUI.color=new Color(.02f,.07f,.09f,.85f);GUI.Box(panel,GUIContent.none);
        GUI.color=new Color(.97f,.92f,.79f);GUI.Label(new Rect(panel.x+12,panel.y+7,panel.width-24,20),"AEGEAN CHART",new GUIStyle(GUI.skin.label){fontSize=13,fontStyle=FontStyle.Bold});
        Rect map=new Rect(panel.x+10,panel.y+31,panel.width-20,panel.height-42);GUI.color=new Color(.06f,.25f,.34f,.95f);GUI.DrawTexture(map,Texture2D.whiteTexture);
        Color[] tints={new Color(.74f,.70f,.48f),new Color(.34f,.55f,.30f),new Color(.73f,.64f,.48f)};
        string[] labels={"COVE","FOREST","OLD CITY"};
        for(int i=0;i<3;i++){Vector2 q=MapPoint(map,new Vector3(i*IslandSpacing,0,0));float w=map.width*76f/280f;float h=map.height*76f/180f;GUI.color=tints[i];GUI.DrawTexture(new Rect(q.x-w*.5f,q.y-h*.5f,w,h),mapIsland);GUI.color=new Color(.95f,.9f,.73f);GUI.Label(new Rect(q.x-w*.5f,q.y-h*.5f-14,w+10,14),labels[i],new GUIStyle(GUI.skin.label){fontSize=8,alignment=TextAnchor.MiddleCenter});if(i>=found){GUI.color=new Color(1f,.65f,.12f);DrawMapDot(map,new Vector3(i*IslandSpacing+(i==0?4:0),0,i==1?-2:3),9);}}
        foreach(IslandPickup item in pickups)if(item&&item.gameObject.activeInHierarchy){GUI.color=new Color(.35f,.92f,.84f);DrawMapDot(map,item.transform.position,4);}
        GUI.color=Color.white;DrawMapDot(map,player.transform.position,9);if(boat){GUI.color=new Color(1f,.68f,.16f);DrawMapDot(map,boat.position,8);}
        GUI.color=Color.white;GUI.Label(new Rect(panel.x+10,panel.y+panel.height-17,panel.width-20,15),"● You     ● Skiff     ● Clue / keepsake",new GUIStyle(GUI.skin.label){fontSize=9});
    }
    Vector2 MapPoint(Rect map,Vector3 world){float nx=Mathf.InverseLerp(-50,230,world.x);float nz=Mathf.InverseLerp(90,-90,world.z);return new Vector2(map.x+nx*map.width,map.y+nz*map.height);}
    void DrawMapDot(Rect map,Vector3 world,float size){Vector2 q=MapPoint(map,world);GUI.DrawTexture(new Rect(q.x-size*.5f,q.y-size*.5f,size,size),mapDot);}
}
public class AdventureClue : MonoBehaviour
{
    CatIslandAdventure owner;int island;Vector3 home;
    public void Setup(CatIslandAdventure g,int i){owner=g;island=i;home=transform.position;}
    void Update(){transform.Rotate(0,60*Time.deltaTime,0);transform.position=home+Vector3.up*(.12f+Mathf.Sin(Time.time*2)*.12f);}
    public void Collect(){if(owner)owner.Collect(this,island);}
}
public class IslandPickup : MonoBehaviour
{
    CatIslandAdventure owner;string itemName;Vector3 home;
    public void Setup(CatIslandAdventure game,string label){owner=game;itemName=label;home=transform.position;}
    void Update(){transform.position=home+Vector3.up*(Mathf.Sin(Time.time*2.6f)*.10f);transform.Rotate(0,65f*Time.deltaTime,0);}
    public void Collect(){if(owner)owner.PickupCollected(itemName);gameObject.SetActive(false);}
}

