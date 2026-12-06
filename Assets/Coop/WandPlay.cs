using System.Collections.Generic;
using System.Net;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace QuestSealDojo
{
    public struct WandInput
    {
        public bool right,left,cast,clear,jump,talk,address,sprint,menu,cycle;
        public float trigger,leftTrigger,turn;
        public Vector2 move;
        public Vector3 rightPos,leftPos;
        public Quaternion rightRot;
        public static WandInput Read(Transform space)
        {
            var result=new WandInput();
            var rd=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            var ld=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            bool ReadPose(InputDevice device,OVRInput.Controller which,out Vector3 pos,out Quaternion rot)
            {
                pos=Vector3.zero;rot=Quaternion.identity;
                if(device.isValid && (device.characteristics&InputDeviceCharacteristics.Controller)!=0 &&
                    device.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked) && tracked &&
                    device.TryGetFeatureValue(CommonUsages.devicePosition,out pos) && device.TryGetFeatureValue(CommonUsages.deviceRotation,out rot))
                {pos=space.TransformPoint(pos);rot=space.rotation*rot;return true;}
                if((OVRInput.GetConnectedControllers()&which)==0 || !OVRInput.GetControllerPositionTracked(which)) return false;
                pos=space.TransformPoint(OVRInput.GetLocalControllerPosition(which));rot=space.rotation*OVRInput.GetLocalControllerRotation(which);return true;
            }
            result.right=ReadPose(rd,OVRInput.Controller.RTouch,out result.rightPos,out result.rightRot);
            result.left=ReadPose(ld,OVRInput.Controller.LTouch,out result.leftPos,out _);
            bool Key(InputDevice dev,InputFeatureUsage<bool> key,OVRInput.RawButton b,OVRInput.Controller which) =>
                (dev.TryGetFeatureValue(key,out bool pressed)&&pressed)||OVRInput.Get(b,which);
            if(result.right)
            {
                rd.TryGetFeatureValue(CommonUsages.trigger,out var trigger);
                result.trigger=Mathf.Max(trigger,OVRInput.Get(OVRInput.RawAxis1D.RIndexTrigger,OVRInput.Controller.RTouch));
                result.cast=Key(rd,CommonUsages.primaryButton,OVRInput.RawButton.A,OVRInput.Controller.RTouch);
                result.cycle=Key(rd,CommonUsages.primary2DAxisClick,OVRInput.RawButton.RThumbstick,OVRInput.Controller.RTouch);
                result.clear=Key(rd,CommonUsages.secondaryButton,OVRInput.RawButton.B,OVRInput.Controller.RTouch);
                rd.TryGetFeatureValue(CommonUsages.primary2DAxis,out var turn);
                result.turn=turn.sqrMagnitude>.001f?turn.x:OVRInput.Get(OVRInput.RawAxis2D.RThumbstick,OVRInput.Controller.RTouch).x;
            }
            if(result.left)
            {
                ld.TryGetFeatureValue(CommonUsages.primary2DAxis,out result.move);
                if(result.move.sqrMagnitude<.001f)result.move=OVRInput.Get(OVRInput.RawAxis2D.LThumbstick,OVRInput.Controller.LTouch);
                result.jump=Key(ld,CommonUsages.primaryButton,OVRInput.RawButton.X,OVRInput.Controller.LTouch);
                result.talk=Key(ld,CommonUsages.secondaryButton,OVRInput.RawButton.Y,OVRInput.Controller.LTouch);
                result.address=Key(ld,CommonUsages.primary2DAxisClick,OVRInput.RawButton.LThumbstick,OVRInput.Controller.LTouch);
                result.menu=Key(ld,CommonUsages.menuButton,OVRInput.RawButton.Start,OVRInput.Controller.LTouch);
                ld.TryGetFeatureValue(CommonUsages.grip,out var grip);
                result.sprint=Mathf.Max(grip,OVRInput.Get(OVRInput.RawAxis1D.LHandTrigger,OVRInput.Controller.LTouch))>.5f;
                ld.TryGetFeatureValue(CommonUsages.trigger,out var lTrig);
                result.leftTrigger=Mathf.Max(lTrig,OVRInput.Get(OVRInput.RawAxis1D.LIndexTrigger,OVRInput.Controller.LTouch));
            }
            return result;
        }
    }

    public sealed class WandPlay : MonoBehaviour
    {
        public OVRCameraRig rig;
        public WandEncounter encounter;
        public GestureTravel travel;
        public Font font;
        public Material ink,shaft,band,gem;
        public GameObject heroWand;
        public GameObject grimoireBookPrefab;
        public Material grimoireMandalaMat;
        public Transform wand;
        public const float TipOffset=.34f;
        readonly WandRecipe recipe=new WandRecipe();
        ArcaneBook book;
        GrimoireProgression grimoire;
        GrimoireBookUI handGrimoire;
        ArcaneTargetingReticle reticle;
        VrTitleMenuUI titleMenu;
        Transform wandTipAnchor;
        SpellFlow charge;
        float chargeStart;
        FirelightCloister cloister;
        MeshCollider outsideGround;
        Quaternion outsideRotation;
        Camera[] roomCameras;
        float[] outsideFarClips;
        bool InCloister=>cloister && cloister.gameObject.activeSelf;
        void EnterCloister(Transform head)
        {
            if(!InCloister)
            {
                outsideGround=travel.ground;outsideRotation=rig.transform.rotation;
                roomCameras=rig.GetComponentsInChildren<Camera>(true);
                outsideFarClips=new float[roomCameras.Length];
                for(int i=0;i<roomCameras.Length;i++)
                {
                    outsideFarClips[i]=roomCameras[i].farClipPlane;
                    roomCameras[i].farClipPlane=Mathf.Min(24,outsideFarClips[i]);
                }
            }
            if(!cloister)cloister=FirelightCloister.Create();
            cloister.SetOccupied(true);travel.ground=cloister.Floor;
            var root=rig.transform;
            var yaw=Vector3.SignedAngle(Vector3.ProjectOnPlane(head.forward,Vector3.up),Vector3.forward,Vector3.up);
            root.RotateAround(head.position,Vector3.up,yaw);
            Vector3 entry=cloister.transform.position;
            root.position+=new Vector3(entry.x-head.position.x,entry.y-root.position.y,entry.z-head.position.z);
            Clear();
        }
        void LeaveCloister()
        {
            if(!InCloister)return;
            cloister.SetOccupied(false);
            travel.ground=outsideGround;rig.transform.rotation=outsideRotation;
            for(int i=0;i<roomCameras.Length;i++)
                if(roomCameras[i])roomCameras[i].farClipPlane=outsideFarClips[i];
        }
        static readonly int[] PracticeSpells={3,10,15,1,0,2,7,14,17,22,6,11,18,19,23,21,4,5,8,12,13,20};
        static readonly string[] PracticeNames={"熔岩火球","霜裂晶枪","枝状雷弧","旋流水珠","岩锥裂地","翠岚风刃","狂沙飓风带","天降陨星雨","圣域晶华莲","虚空星门·黑洞","泥沼咒链笼","焰风焚天凤","巴洛克时之沙漏","星穹天球仪","镇魂圣钟·陨星","裂空双月斩","星尘秘弹","苍穹星盾","陨火星陨彗","沧澜螺旋柱","炽炎啸天神龙","裂地极霜晶簇"};
        int practiceIndex;
        void CyclePracticeSpell()
        {
            practiceIndex=(practiceIndex+1)%PracticeSpells.Length;
            chargeStart=Time.time;
            Note(PracticeNames[practiceIndex]+" · A 施放",1.8f);
        }
        bool ActiveSpell(out SpellVfxSpec spec,out SpellMix mix,out float damage)
        {
            if(InCloister)
            {
                var spell=GrimoireRegistry.Get(PracticeSpells[practiceIndex]);
                spec=spell.ToVfxSpec();spec.practiceElement=true;spec.name=PracticeNames[practiceIndex];
                mix=spell.ToSpellMix();damage=spell.damageMultiplier;return true;
            }
            return grimoire.TryGetActiveSpec(out spec,out mix,out damage);
        }
        PalworldMapSystem mapSystem;
        readonly List<Vector3> points=new List<Vector3>(512);
        readonly List<LineRenderer> marks=new List<LineRenderer>();
        static readonly string[] GlyphNames={"地","水","风","火","星尘"};
        LineRenderer writing,aim;
        Text hud;string lastText,lastGlyph="";
        bool drawing,locked,focused=true,seedButtons=true;
        int chosenForm,recordingKind;
        WandInput prior;
        TouchScreenKeyboard keyboard;
        float noticeUntil,readyAt;
        string notice="";
        public static Transform CreateWand(Transform parent,WandPlay play)
        {
            return FirelightCloister.MakeWand(parent);
        }
        public static Transform MakeWand(Transform parent,Material wood,Material metal,Material crystal)
        {
            var root=new GameObject("Touch wand").transform;root.SetParent(parent,false);
            void Part(string label,PrimitiveType type,Vector3 scale,float z,Material material)
            {
                var g=GameObject.CreatePrimitive(type);g.name=label;g.transform.SetParent(root,false);
                g.transform.localPosition=Vector3.forward*z;
                g.transform.localRotation=type==PrimitiveType.Cylinder?Quaternion.Euler(90,0,0):Quaternion.Euler(0,0,45);
                g.transform.localScale=scale;g.GetComponent<Collider>().enabled=false;g.GetComponent<Renderer>().sharedMaterial=material;
            }
            Part("Walnut grip",PrimitiveType.Cylinder,new Vector3(.032f,.18f,.032f),.10f,wood);
            for(int i=0;i<3;i++)Part("Brass binding",PrimitiveType.Cylinder,new Vector3(.040f,.007f,.040f),.024f+i*.106f,metal);
            Part("Crystal nib",PrimitiveType.Cube,new Vector3(.034f,.034f,.098f),.291f,crystal);
            return root;
        }
        LineRenderer Line(string name,float width)
        {
            var g=new GameObject(name);g.transform.SetParent(transform,false);var line=g.AddComponent<LineRenderer>();
            line.useWorldSpace=true;line.widthMultiplier=width;line.sharedMaterial=ink;line.numCapVertices=3;line.positionCount=0;return line;
        }
        public static Text Label(Transform parent,Font font,Vector3 local,float scale,int w,int h,int size)
        {
            var g=new GameObject("Field readout",typeof(RectTransform),typeof(Canvas));
            var rect=(RectTransform)g.transform;rect.SetParent(parent,false);rect.localPosition=local;rect.localScale=Vector3.one*scale;
            rect.sizeDelta=new Vector2(w,h);g.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            var child=new GameObject("Text",typeof(RectTransform),typeof(CanvasRenderer),typeof(Text),typeof(Outline));
            var r=(RectTransform)child.transform;r.SetParent(rect,false);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
            var t=child.GetComponent<Text>();t.font=font;t.fontSize=size;t.alignment=TextAnchor.MiddleCenter;t.raycastTarget=false;t.color=new Color(1,.96f,.77f);
            var outline=child.GetComponent<Outline>();outline.effectColor=new Color(.09f,.09f,.06f,.86f);outline.effectDistance=new Vector2(2,-2);return t;
        }
        void Start()
        {
            var ovrMgr=rig?rig.GetComponent<OVRManager>():null;
            if(ovrMgr) ovrMgr.trackingOriginType=OVRManager.TrackingOrigin.FloorLevel;
            book=new ArcaneBook(true);
            grimoire=new GrimoireProgression(true,null,true);
            GrimoireProgression.OnSpellUnlocked+=HandleSpellUnlocked;
            if(!wand)wand=CreateWand(transform,this);
            writing=Line("Active stroke",.008f);aim=Line("Wand sight",.002f);
            if(rig && rig.centerEyeAnchor) hud=Label(rig.centerEyeAnchor,font,new Vector3(0,.225f,1.1f),.00058f,1380,190,34);
            try
            {
                var bookGo=new GameObject("LeftHandGrimoire");
                bookGo.transform.SetParent(transform,false);
                handGrimoire=bookGo.AddComponent<GrimoireBookUI>();
                handGrimoire.Initialize(grimoire,font,grimoireBookPrefab,grimoireMandalaMat,false);
            }
            catch(System.Exception ex){Debug.LogException(ex);}
            try{reticle=ArcaneTargetingReticle.Create(transform,font);}
            catch(System.Exception ex){Debug.LogException(ex);}
            try
            {
                titleMenu=VrTitleMenuUI.Create(transform,font,true);
                if(rig && rig.centerEyeAnchor) titleMenu.SnapInFrontOf(rig.centerEyeAnchor);
                if (titleMenu.IsMenuOpen && rig && rig.centerEyeAnchor)
                    Debug.Log("QuestDojo: XR title menu ready");
            }
            catch(System.Exception ex){Debug.LogException(ex);}
            wandTipAnchor=new GameObject("WandTipParryAnchor").transform;
            wandTipAnchor.SetParent(transform,false);
            mapSystem=Object.FindFirstObjectByType<PalworldMapSystem>();
        }
        void OnDestroy()
        {
            if(cloister)SpellForms.DestroyObject(cloister.gameObject);
            GrimoireProgression.OnSpellUnlocked-=HandleSpellUnlocked;
        }
        void HandleSpellUnlocked(GrimoireSpellDef def)
        {
            if(def!=null && grimoire!=null)
            {
                ArcaneAudioHaptics.PlayUnlockFanfare();
                Note($"✦ 魔典解锁新法术：【{def.name}】({grimoire.UnlockedCount}/{grimoire.TotalCount})",3.2f);
            }
        }
        void Note(string s,float duration=1.6f){notice=s;noticeUntil=Time.unscaledTime+duration;}
        void CancelStroke(){drawing=false;points.Clear();if(writing)writing.positionCount=0;}
        void Clear()
        {
            CancelStroke();recipe.Clear();lastGlyph="";chosenForm=0;recordingKind=0;
            foreach(var line in marks)Destroy(line.gameObject);marks.Clear();
        }
        void StartStroke(Vector3 tip)
        {
            drawing=true;points.Clear();points.Add(tip);writing.positionCount=1;writing.SetPosition(0,tip);
        }
        void Point(Vector3 tip)
        {
            if(Vector3.Distance(tip,points[points.Count-1])<.0035f)return;
            if(points.Count>=640)
            {
                int n=0;for(int i=0;i<points.Count;i+=2)points[n++]=points[i];
                points.RemoveRange(n,points.Count-n);writing.positionCount=n;writing.SetPositions(points.ToArray());
            }
            points.Add(tip);writing.positionCount=points.Count;writing.SetPosition(points.Count-1,tip);
        }
        void Finish()
        {
            Transform head=rig && rig.centerEyeAnchor ? rig.centerEyeAnchor : transform;
            var sig=ArcaneBook.Signature(points,head.right,head.up);
            Glyph glyph=WandRunes.Read(points);

            // Custom glyph binding mode: let the player bind ANY hand-drawn symbol to an unlocked element!
            if(recordingKind>0)
            {
                string err=book.Bind(recordingKind,sig,glyph);
                Note(err==""?$"已绑定专属符文：{SpellMix.Names[recordingKind]}":err,2.2f);
                recordingKind=0;
                CancelStroke();
                return;
            }

            // 1. Check form gesture (S-stroke -> Dragon, Vertical stroke -> Pillar)
            int formGesture=ArcaneBook.Form(sig);
            if(formGesture!=0 && book.FormKnown(formGesture))
            {
                chosenForm=formGesture;
                lastGlyph=formGesture==SpellForms.Dragon?"龙形展开":"柱形展开";
                Note("切换形态："+SpellForms.FormName(chosenForm),1.4f);
            }
            else
            {
                // 2. Check custom player-recorded glyph alias before falling back to base rune
                int aliasKind=glyph==Glyph.Wild ? book.Match(sig) : 0;
                if(aliasKind>0)
                {
                    recipe.AddKind(aliasKind);
                    lastGlyph=SpellMix.Names[aliasKind]+"(自绘符)";
                }
                else
                {
                    recipe.Add(glyph);
                    lastGlyph=GlyphNames[(int)glyph];
                }
            }

            if(points.Count>1)
            {
                var line=Line(lastGlyph,.005f);line.positionCount=points.Count;line.SetPositions(points.ToArray());
                var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",CurrentSpell().Tint);line.SetPropertyBlock(block);
                marks.Add(line);if(marks.Count>16){Destroy(marks[0].gameObject);marks.RemoveAt(0);}
                ArcaneAudioHaptics.PlayStrokeChime(recipe.Count);
            }
            CancelStroke();
        }
        SpellMix CurrentSpell()
        {
            var s=recipe.Mix();
            s.form=chosenForm;
            return s;
        }
        void OnApplicationFocus(bool focus){focused=focus;seedButtons=true;locked=true;if(!focus)CancelStroke();}
        void OnApplicationPause(bool paused){if(paused){locked=true;seedButtons=true;CancelStroke();}}
        void LateUpdate()
        {
            if(!rig || !rig.trackingSpace || !rig.centerEyeAnchor || !hud)return;
            var head=rig.centerEyeAnchor;
            var input=focused?WandInput.Read(rig.trackingSpace):default;
            if(seedButtons){prior=input;locked=input.trigger>.28f;seedButtons=false;}
            if(keyboard!=null && keyboard.status!=TouchScreenKeyboard.Status.Visible)
            {
                if(keyboard.status==TouchScreenKeyboard.Status.Done)
                {
                    string ip=keyboard.text.Trim();
                    if(ip=="" || IPAddress.TryParse(ip,out var parsed) && parsed.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork)
                    {encounter.SetAddress(ip);Note("正在连接房间");}else Note("请输入有效的 IPv4 地址");
                }
                keyboard=null;
            }
            bool keyboardOpen=keyboard!=null;
            if(!encounter.Online && !InCloister)encounter.PopulateWilds(head);
            if(encounter.Hunt){
                encounter.Hunt.ExplorerPresent=!InCloister;
                encounter.Hunt.Paused=!focused || keyboardOpen || (titleMenu && titleMenu.IsMenuOpen);
                if(encounter.Hunt.NeedsRespawn && !encounter.Hunt.Paused){
                    var shift=head.position-rig.transform.position;
                    rig.transform.position=new Vector3(-shift.x,0,-shift.z);
                    encounter.Hunt.RevivePlayer();Note("已在王城观景台苏醒",2.5f);
                }
            }
            if(!keyboardOpen && input.address&&!prior.address && !drawing && TouchScreenKeyboard.isSupported)
                keyboard=TouchScreenKeyboard.Open(PlayerPrefs.GetString(WandEncounter.HostKey,""),TouchScreenKeyboardType.NumbersAndPunctuation,false,false,false,false,"房间 IP（留空自动发现）");
            if(!input.right){CancelStroke();locked=true;}else if(input.trigger<.28f)locked=false;
            wand.gameObject.SetActive(input.right);
            Vector3 forward=input.rightRot*Vector3.forward,tip=input.rightPos+forward*TipOffset;
            if(input.right)wand.SetPositionAndRotation(input.rightPos,input.rightRot);
            if(wandTipAnchor){wandTipAnchor.position=tip;PalBossProjectile.CurrentWandTip=input.right?wandTipAnchor:null;}
            PlayerVitality.TickRegen(Time.deltaTime);

            // Toggle Pause Menu with Left Controller Menu button during gameplay
            if(titleMenu && !titleMenu.IsMenuOpen && !keyboardOpen && input.menu && !prior.menu)
            {
                CancelStroke();
                titleMenu.Open(true,head);
            }

            // While Start / Pause VR Menu is open, route Wand Laser & Thumbstick straight to the 3D Floating Title Screen!
            if(titleMenu && titleMenu.IsMenuOpen)
            {
                if(charge)charge.HideWandCharge();
                if(handGrimoire) handGrimoire.SetOpen(false);
                if(reticle) reticle.UpdateReticle(tip,forward,head,false,Color.white,Color.white,5,1f,Time.deltaTime);
                if(hud && lastText!=""){hud.text="";lastText="";}
                bool confirmBtn=input.cast || input.trigger>=0.72f;
                var menuAct=titleMenu.TickMenu(head,input.right,tip,forward,input.move,confirmBtn,input.clear,Time.deltaTime);
                if(menuAct==VrMenuAction.StartAdventure)
                {
                    locked=true;
                    Note("欢迎踏入王城翠谷！右扳机画符 · 左扳机翻魔典 · 左握把+A 放黑洞",3.5f);
                }
                else if(menuAct==VrMenuAction.StartForbiddenShowcase)
                {
                    locked=true;
                    if(grimoire!=null) grimoire.Equip(360);
                    Note("✦ 已直接装配【黑洞·终焉奇点】！瞄准河谷按右手 A 键即可施放！",4.2f);
                }
                else if(menuAct==VrMenuAction.FirelightPractice)
                {
                    locked=true;practiceIndex=0;EnterCloister(head);
                    Note("元素试炼 · 按下右摇杆换法术，按 A 施放",3.2f);
                }
                else if(menuAct==VrMenuAction.ResetToTerrace)
                {
                    locked=true;
                    LeaveCloister();rig.transform.position=Vector3.zero;
                    Note("已传送回王城观景台",2.2f);
                }
                else if(menuAct==VrMenuAction.OpenLanKeyboard && TouchScreenKeyboard.isSupported)
                {
                    keyboard=TouchScreenKeyboard.Open(PlayerPrefs.GetString(WandEncounter.HostKey,""),TouchScreenKeyboardType.NumbersAndPunctuation,false,false,false,false,"房间 IP（留空自动发现）");
                }
                else if(menuAct==VrMenuAction.QuitGame)
                {
                    Application.Quit();
                }
                encounter.SendPose(head,input.leftPos,input.rightPos,(input.left?1:0)|(input.right?2:0));
                prior=input;
                return;
            }
            // Hold Left Index Trigger to open & browse the 3D Floating Left-Hand Grimoire Spellbook!
            bool grimoireOpen=input.left && !keyboardOpen && !drawing && input.leftTrigger>.45f;
            if(handGrimoire)
            {
                handGrimoire.SetOpen(grimoireOpen);
                if(grimoireOpen)
                {
                    string fb=handGrimoire.TickLeftHand(input.leftPos,head,input.move,input.jump,input.talk,Time.deltaTime);
                    if(!string.IsNullOrEmpty(fb)) Note(fb,2.4f);
                }
            }

            if(InCloister && input.cycle && !prior.cycle && !drawing && !grimoireOpen && !keyboardOpen)
                CyclePracticeSpell();
            Vector3 castDir=(reticle && reticle.HasTarget)?reticle.AimDirection:forward;
            if(!keyboardOpen && input.right)
            {
                if(input.clear&&!prior.clear)
                {
                    // Hold Left Grip + Press B to enter Custom Glyph Recording Mode for current unlocked element!
                    if(input.sprint && recipe.Count>0 && recordingKind==0)
                    {
                        var cur=CurrentSpell();
                        if(book!=null && book.Knows(cur.kind)){recordingKind=cur.kind;Note($"录符模式：画专属图案绑定【{SpellMix.Names[cur.kind]}】",2.6f);}
                        else Note("先施放解锁该属性再录专属符文");
                    }
                    else if(recipe.Count==0 && !drawing && recordingKind==0)
                    {
                        PalSphereCapture.Throw(tip,castDir,encounter.effects,font);
                        Note("掷出帕鲁球！命中残血帕鲁收服率 95%",2.0f);
                    }
                    else {Clear();locked=input.trigger>.28f;Note("已清空");}
                }
                else
                {
                    if(!locked&&!drawing && input.trigger>=.62f)StartStroke(tip);
                    if(drawing){Point(tip);if(input.trigger<.28f)Finish();}
                    if(input.cast&&!prior.cast && Time.unscaledTime>=readyAt)
                    {
                        if(drawing){Finish();locked=true;}
                        // 1. Instant Cataclysmic Forbidden Art Trigger: Hold Left Grip + Press A (defaults to Event Horizon Black Hole!), OR cast equipped Forbidden Art from Grimoire!
                        ForbiddenArtKind equippedArt=ForbiddenArtKind.None;
                        string equippedArtName="";
                        bool isForbiddenEquipped=!InCloister && grimoire!=null && grimoire.TryGetEquippedForbiddenArt(out equippedArt,out equippedArtName);
                        if(input.sprint || (recipe.Count==0 && isForbiddenEquipped))
                        {
                            ForbiddenArtKind toCast=isForbiddenEquipped?equippedArt:ForbiddenArtKind.BlackHole;
                            Vector3 dropPt=(reticle && reticle.AimPoint.sqrMagnitude>0.1f)?reticle.AimPoint:(tip+castDir*16f);
                            if(Physics.Raycast(dropPt+Vector3.up*10f,Vector3.down,out var gh,24f,1<<SealEffects.FieldLayer)) dropPt.y=gh.point.y;
                            ForbiddenArtRunner.Cast(toCast,dropPt,castDir,encounter.effects,font);
                            Note($"✦ 太古禁咒降临：【{ForbiddenArtRunner.TitleForArt(toCast)}】！",3.0f);
                            Clear();readyAt=Time.unscaledTime+1.2f;
                        }
                        else if(recipe.Count>0)
                        {
                            var spell=CurrentSpell();
                            string unlocked=book!=null?book.Discover(spell,recipe.ElementCount(Glyph.Water),recipe.ElementCount(Glyph.Fire)):"";
                            var newly=grimoire!=null?grimoire.OnSpellCast(spell,recipe.ElementCount(Glyph.Water),recipe.ElementCount(Glyph.Fire)):null;
                            var vfxSpec=SpellVfxCatalog.FromMix(spell);
                            encounter.Cast(spell,tip,castDir);
                            if(newly!=null && newly.Count>0)
                                Note($"✦ 魔典解锁：【{string.Join("、",newly.ConvertAll(x=>x.name))}】· {vfxSpec.name}",2.8f);
                            else
                                Note(unlocked.Length>0?$"解锁【{unlocked}】· {vfxSpec.name}":vfxSpec.name+" · 已施放",2.0f);
                            Clear();readyAt=Time.unscaledTime+.39f;
                        }
                        else if(grimoire!=null && ActiveSpell(out var gSpec,out var gMix,out var gDmg))
                        {
                            grimoire.OnSpellCast(gMix,0,0);
                            encounter.CastSpec(gMix,gSpec,gDmg,tip,castDir);
                            Note($"✦ 魔典直放：【{gSpec.name}】",1.8f);
                            readyAt=Time.unscaledTime+.42f;
                        }
                        else Note("右扳机画符 · 左扳机翻魔典 · 左握把+A 直接召唤【黑洞禁咒】！");
                    }
                }
            }
            if(!grimoireOpen && input.talk&&!prior.talk && !keyboardOpen)
            {
                if(mapSystem && mapSystem.TryFastTravel(rig.transform))
                    Note("✦ 巨鹰雕像星界传送完成！",2.2f);
                else if(!encounter.Talk(head.position))
                    Note(encounter.Phase==1?"守住营地，击退晶怪":"走近王城守望者或巨鹰雕像，再按 Y");
            }
            bool evadeKey=encounter.Hunt && encounter.Hunt.enabled && !InCloister && input.move.sqrMagnitude>.09f;
            bool jumpPressed=focused && !keyboardOpen && !grimoireOpen && !drawing && input.jump&&!prior.jump;
            if(evadeKey && jumpPressed && encounter.Hunt.Dodge())travel.BeginSidestep(head,input.move);
            travel.ControllerTick(rig.transform,head,input.move,input.turn,input.sprint,!evadeKey && jumpPressed,
                !focused || (!input.left && !input.right)||drawing||keyboardOpen||grimoireOpen,Time.deltaTime);
            encounter.SendPose(head,input.leftPos,input.rightPos,(input.left?1:0)|(input.right?2:0));
            SpellVfxSpec eqSpec=default;
            SpellMix eqMix=default;
            bool hasEquipped=grimoire!=null && ActiveSpell(out eqSpec,out eqMix,out _);
            bool gathering=input.right && !keyboardOpen && !grimoireOpen && (drawing || recipe.Count>0 || hasEquipped || input.sprint);
            if(gathering)
            {
                int element=recipe.Count>0 ? CurrentSpell().kind : (input.sprint ? 16 : hasEquipped ? eqSpec.primaryElement : 5);
                int field=recipe.Count==0 && !input.sprint && hasEquipped?eqSpec.fieldMagic:0;
                if(!charge)
                {
                    charge=SpellFlow.Create(wand,SpellFlow.Stage.Charge,element,field);
                    charge.EnableWandLighting();
                    charge.transform.localPosition=Vector3.forward*TipOffset;
                    chargeStart=Time.time;
                }
                if(!charge.gameObject.activeSelf) {charge.gameObject.SetActive(true);chargeStart=Time.time;}
                charge.SetElement(element,field);
                charge.transform.localScale=Vector3.one*(drawing ? .10f : .083f);
                float elapsed=Time.time-chargeStart;
                float readiness=Mathf.SmoothStep(0,1,elapsed/.23f);
                float release=1-Mathf.Clamp01((readyAt-Time.unscaledTime)/.32f);
                charge.Sample(elapsed+1.4f,readiness*release);
            }
            else if(charge)charge.HideWandCharge();
            aim.positionCount=0;
            if(reticle)
            {
                bool showReticle=!InCloister && input.right && !drawing && !keyboardOpen;
                int activeKind=recipe.Count>0?CurrentSpell().kind:(hasEquipped?eqMix.kind:5);
                Color rc1=recipe.Count>0?CurrentSpell().Tint:(hasEquipped?SpellVfxCatalog.ElementColor(eqSpec.primaryElement):new Color(0.28f,0.92f,1f));
                Color rc2=hasEquipped?SpellVfxCatalog.ElementColor(eqSpec.secondaryElement):new Color(1f,0.84f,0.34f);
                float aoeR=recipe.Count>0?(1.15f+0.55f*CurrentSpell().power):(hasEquipped?2.2f:1.25f);
                reticle.UpdateReticle(tip,forward,head,showReticle,rc1,rc2,activeKind,aoeR,Time.deltaTime);
            }
            string spellPreview=recipe.Count>0?SpellVfxCatalog.FromMix(CurrentSpell()).name:(hasEquipped?$"魔典【{eqSpec.name}】":"");
            string reaction=encounter && !string.IsNullOrEmpty(encounter.LastReactionNotice)?" · "+encounter.LastReactionNotice:"";
            string bookTag=grimoire!=null?$"魔典 {grimoire.UnlockedCount}/{grimoire.TotalCount}":"魔典 6/36";
            string action=recordingKind>0?$"录符模式 · 绘制【{SpellMix.Names[recordingKind]}】专属图形":
                grimoireOpen?$"✦ 翻阅魔典（左摇杆翻章/选咒 · X装配 · Y双咒熔炼）· {bookTag}":
                drawing?"正在画符 · 松开扳机收笔":recipe.Count>0?$"{lastGlyph} · {recipe.Count} 笔 · {spellPreview}  [A] 施放":
                (Time.unscaledTime<noticeUntil?notice:(!input.right?"拿起右手柄，让头显看到手柄":
                    (hasEquipped?$"已装配 {spellPreview} [A直放] · 按住左扳机翻魔典 / 右扳机画符":"按住右扳机画符 · 按住左扳机翻开3D魔典 [X装配/Y熔炼]")));
            string quest=encounter.Phase==1?$"晶怪 {encounter.Kills}/3   营火 {encounter.Ward}/6{reaction}":encounter.Phase==2?"守护成功 · 找守望者再挑战":encounter.Phase==3?"营火熄灭 · 找守望者再挑战":"走近守望者，按 Y 接任务";
            string biomeTag=PalworldMapSystem.BiomeName(head.position);
            if(!encounter.Online && encounter.Hunt && encounter.Hunt.Status!="")quest=encounter.Hunt.Status;
            string vitTag=$"护盾 {PlayerVitality.Hp}/100 · 收服 {PlayerVitality.CapturedCount}";
            string text=action+"\n"+biomeTag+"   ·   "+vitTag+"   ·   "+bookTag+"   ·   "+quest;
            if(InCloister && !drawing && recipe.Count==0)text=Time.unscaledTime<noticeUntil?notice:"";
            if(text!=lastText){hud.text=text;lastText=text;}
            prior=input;
        }
    }
}
