using UnityEngine;
using UnityEngine.InputSystem;
namespace Study.AshenVault
{
    public sealed partial class AshenVault
    {
        static readonly Color Gold=new Color(.96f,.78f,.48f),Paper=new Color(.97f,.921f,.84f),
            Ruby=new Color(.73f,.105f,.062f),Ink=new Color(.036f,.026f,.035f,.9f),Edge=new Color(.48f,.337f,.215f);
        float UIScale=>Mathf.Min(Screen.width/1440f,Screen.height/815f);
        GUIStyle caption;
        Font language;
        bool TouchUI=>Application.isMobilePlatform||usingTouch;
        bool usingTouch;
        Vector2 touchAxis;
        float w,h;
        void ReadTouch(ref Vector3 movement,ref bool swing,ref bool heavy,ref bool evade){
            var screen=Touchscreen.current;
            if(screen==null)return;
            bool began=false;
            foreach(var finger in screen.touches)if(finger.press.isPressed)began=true;
            if(began)usingTouch=true;
            if(!TouchUI)return;
            swing=heavy=evade=false;movement=Vector3.zero;touchAxis=Vector2.zero;
            float W=Screen.width/UIScale,H=Screen.height/UIScale;
            foreach(var finger in screen.touches){
                if(!finger.press.isPressed)continue;
                Vector2 p=finger.position.ReadValue()/UIScale;
                if(Phase>=Victory){if(finger.press.wasPressedThisFrame)ResetFight();return;}
                if(p.x<W*.5f){
                    touchAxis=Vector2.ClampMagnitude((p-new Vector2(154,148))/86,1);
                    if(touchAxis.sqrMagnitude>.07f)movement=new Vector3(touchAxis.x,0,touchAxis.y).normalized;
                }else if(Vector2.Distance(p,new Vector2(W-248,118))<77)heavy=true;
                else if(Vector2.Distance(p,new Vector2(W-116,253))<68)evade=finger.press.wasPressedThisFrame;
                else swing=true;
            }
            if(Nearest()>20&&movement!=Vector3.zero)aim=movement;
        }
        void RectFill(float x,float y,float a,float b,Color color){
            GUI.color=color;GUI.DrawTexture(new Rect(x,y,a,b),Texture2D.whiteTexture);
        }
        void Diamond(float x,float y,float size,Color c){
            var mat=GUI.matrix;GUIUtility.RotateAroundPivot(45,new Vector2(x,y));
            RectFill(x-size*.5f,y-size*.5f,size,size,c);
            RectFill(x-size*.5f+2,y-size*.5f+2,size-4,size-4,Ink);
            GUI.matrix=mat;
        }
        void TextAt(string text,float x,float y,int size,Color color,TextAnchor align=TextAnchor.MiddleCenter){
            caption.fontSize=size;caption.alignment=align;
            Rect rect=new Rect(x-(align==TextAnchor.MiddleCenter?370:0),y-size,740,2*size);
            GUI.color=new Color(0,0,0,.94f*color.a);rect.position+=new Vector2(1,2);
            GUI.Label(rect,text,caption);rect.position-=new Vector2(1,2);
            GUI.color=color;GUI.Label(rect,text,caption);
        }
        void Bar(float x,float y,float length,float thick,float pct,Color col,bool fancy=false){
            float left=x-length/2,top=y-thick/2;
            RectFill(left-3,top-3,length+6,thick+6,Ink);
            RectFill(left-1,top-1,length+2,thick+2,Edge);
            RectFill(left,top,length,thick,new Color(.075f,.025f,.018f));
            RectFill(left,top,length*pct,thick,col);
            RectFill(left,top,length*pct,thick*.24f,new Color(1,.76f,.55f,.41f));
            if(fancy){ Diamond(left-10,y,11,Gold);Diamond(left+length+10,y,11,Gold); }
        }
        Vector2 Project(Vector3 p){
            var v=view.WorldToScreenPoint(p);
            return new Vector2(v.x/UIScale,h-v.y/UIScale);
        }
        void Skill(float x,float y,string key,string name,float cd,float period){
            TextAt(cd>0?cd.ToString("0.0")+" s":key,x,y,15,cd>0?Gold:new Color(.68f,.85f,.94f));
            TextAt(name,x,y+25,21,cd>0?Edge:Paper);
            RectFill(x-60,y+44,120,2,Edge);
            RectFill(x-60,y+44,120*(1-cd/period),2,Gold);
        }
        void OnGUI(){
            if(Event.current.type!=EventType.Repaint||hero==null)return;
            if(caption==null){
                language=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Noto Sans CJK SC","Droid Sans Fallback","Arial"},24);
                caption=new GUIStyle(GUI.skin.label){padding=new RectOffset(),wordWrap=false};
                if(language)caption.font=language;
                caption.normal.textColor=Color.white;
            }
            Matrix4x4 old=GUI.matrix;Color oldColor=GUI.color;
            float s=UIScale;w=Screen.width/s;h=Screen.height/s;float mid=w*.5f;
            GUI.matrix=Matrix4x4.Scale(new Vector3(s,s,1));
            if(hit>0)RectFill(0,0,w,h,new Color(.64f,0,0,hit*.4f));
            if(Phase==Opening){
                RectFill(23,20,250,97,new Color(.026f,.018f,.015f,.63f));
                Diamond(49,47,17,Gold);Diamond(49,47,9,Gold);
                TextAt("灰 烬 圣 所",78,46,25,Gold,TextAnchor.MiddleLeft);
                RectFill(36,70,219,1,Edge);
                TextAt("肃清亡骸   "+Kills+" / 6",40,92,18,Paper,TextAnchor.MiddleLeft);
                for(int i=1;i<7;i++){
                    Unit u=units[i];if(u.hp<=0)continue;
                    var p=Project(u.pos+Up*(u.Bow?1.92f:2.1f));
                    Bar(p.x,p.y,62,4,u.hp/u.max,u.Bow?new Color(.25f,.56f,.68f):Ruby);
                }
            }else if(Phase==Duel){
                TextAt("缚 烬 者   ·   沃 尔 加 斯",mid,40,25,Gold);
                Bar(mid,71,580,13,boss.hp/boss.max,Ruby,true);
            }else if(Phase==Arrival){
                TextAt("封 印 已 破",mid,h*.23f,35,Gold);
                TextAt("缚烬者即将降临",mid,h*.23f+41,20,Paper);
            }
            foreach(var n in numbers){
                var p=Project(n.position+Up*n.age*1.21f);
                var c=n.red?new Color(1,.32f,.18f):n.damage==87?Gold:Paper;
                c.a=Mathf.Clamp01((.72f-n.age)*3.5f);
                TextAt(n.damage.ToString(),p.x,p.y,n.damage==87?29:21,c);
            }
            if(!Started)TextAt(TouchUI?"左侧移动     右侧攻击     自动瞄准最近的敌人":"WASD 移动开始战斗     ·     鼠标瞄准     ·     滚轮缩放",mid,h-154,18,Paper);
            float width=TouchUI?428:578;
            RectFill(mid-width/2,h-126,width,103,Ink);
            RectFill(mid-width/2,h-127,width,1,Edge);
            RectFill(mid-width/2,h-23,width,1,Edge);
            Bar(mid,h-111,width-62,10,hero.hp/hero.max,Ruby,true);
            TextAt("野蛮人    "+hero.hp.ToString("0")+"  /  "+hero.max,mid,h-91,16,Paper);
            if(TouchUI){
                TextAt("先祖之锤    "+(hammerCD>0?hammerCD.ToString("0.0")+" s":"就绪"),mid,h-56,19,Gold);
                Diamond(154,h-148,125,Edge);Diamond(154+touchAxis.x*65,h-148-touchAxis.y*65,38,Gold);
                void key(float x,float y,string label,float cd){
                    Diamond(x,y,88,cd>0?Edge:Gold);
                    TextAt(cd>0?cd.ToString("0.0"):label,x,y,22,cd>0?Edge:Paper);
                }
                key(w-116,h-118,"横扫",0);key(w-248,h-118,"重锤",hammerCD);key(w-116,h-253,"闪避",rollCD);
            }else{
                Skill(mid-178,h-72,"左键 / J","横扫",0,1);
                Skill(mid,h-72,"右键 / Q","先祖之锤",hammerCD,Cooldown);
                Skill(mid+178,h-72,"空格","闪避",rollCD,1.45f);
            }
            if(Phase>=Victory){
                RectFill(0,0,w,h,new Color(.017f,.01f,.014f,.38f));
                RectFill(mid-288,h*.46f-76,576,159,Ink);
                RectFill(mid-288,h*.46f-76,576,2,Edge);RectFill(mid-288,h*.46f+82,576,2,Edge);
                TextAt(Phase==Victory?"圣 所 已 肃 清":"英 雄 陨 落",mid,h*.46f-20,38,Gold);
                TextAt(TouchUI?"点击屏幕重新挑战":"按 R 重新挑战",mid,h*.46f+36,20,Paper);
            }
            GUI.matrix=old;GUI.color=oldColor;
        }
        void OnDestroy(){if(language)Destroy(language);if(plume)Destroy(plume);if(echoMat)Destroy(echoMat);}
    }
}
