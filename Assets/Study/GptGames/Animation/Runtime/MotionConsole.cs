using UnityEngine;
using UnityEngine.UI;
using Cmd = GptGames.MotionAtlas.MotionPad.Command;
using Shape = GptGames.MotionAtlas.AtlasMark.Shape;

namespace GptGames.MotionAtlas
{
    public sealed class MotionConsole : MonoBehaviour
    {
        [System.Serializable]
        public struct Cell
        {
            public MotionPad pad;
            public Text primary, secondary, number;
            public AtlasMark background;
        }

        public GameObject chrome, libraryPanel, showButton;
        public Text title, code, time, frame, speed, actionCount, viewText, hint, readout, subject, libraryCount;
        public AtlasMark pause, cycle, groupIcon;
        public RectTransform bar, head;
        public AtlasMark[] motionStyles, tabs;
        public Text[] motionLabels, tabNames;
        public Cell[] entries;
        public RectTransform[] labels;
        public Text[] nameplates;
        public AtlasMark[] plates;
        public AtlasMark[] trackStyles;
        public Text[] trackLabels;
        public Text libraryTarget;
        public GameObject switcher;
        public Color gold, ivory, dark, muted;
        public MotionGallery gallery;
        public bool IsLibraryOpen => libraryPanel.activeSelf;
        public bool IsHidden => !chrome.activeSelf;
        public bool IsScrubbing { get; private set; }
        int previousFrame = -2;

        public void Connect(MotionGallery host)
        {
            gallery = host;
            Hint(null);
            SetHidden(false);
            OpenLibrary(false);
        }

        public void SetHidden(bool state)
        {
            if (state) OpenLibrary(false);
            chrome.SetActive(!state);
            showButton.SetActive(state);
            Hint(null);
        }
        public void Dismiss()
        {
            if (IsLibraryOpen) OpenLibrary(false);
            else if (IsHidden) SetHidden(false);
            else if (gallery.focus >= 0) gallery.Focus(-1);
            else gallery.ResetView();
        }

        public void OpenLibrary(bool show)
        {
            if (show && IsHidden) SetHidden(false);
            libraryPanel.SetActive(show);
            IsScrubbing = false;
            Hint(null);
            if (!show) return;
            if (libraryTarget)
                libraryTarget.text = gallery.independent ? "为" + gallery.cast[gallery.Center].title + "选择动作" : "三人同步播放";
            FillLibrary(gallery.Selected.group < tabs.Length ? gallery.Selected.group : 0);
        }

        void FillLibrary(int group)
        {
            for (int i=0;i<tabs.Length;i++)
            {
                tabs[i].gameObject.SetActive(group==i);
                tabNames[i].color = i==group ? dark : ivory;
            }
            int count = 0;
            for (int i=0; i<gallery.motions.Length; ++i)
            {
                var entry = gallery.motions[i];
                if (entry.group != group) continue;
                var cell=entries[count++];
                cell.pad.gameObject.SetActive(true);
                cell.pad.argument=i;
                cell.primary.text=entry.title;
                cell.secondary.text=entry.key;
                cell.number.text=(i+1).ToString("00");
                cell.number.color=cell.primary.color=i==gallery.index ? gold : ivory;
                cell.secondary.color=i==gallery.index ? ivory : muted;
                cell.background.color=i==gallery.index?new Color(.19f,.29f,.34f,1):new Color(.105f,.158f,.22f,1);
            }
            for(int i=count;i<entries.Length;i++) entries[i].pad.gameObject.SetActive(false);
            libraryCount.text=count+" 个动作";
        }

        public void Activate(Cmd command,int argument,int clicks=1)
        {
            Hint(null);
            switch (command)
            {
                case Cmd.Pick: gallery.Pick(argument<0?gallery.motions.Length-1:argument); break;
                case Cmd.Category: FillLibrary(argument); break;
                case Cmd.ToggleLibrary: OpenLibrary(!IsLibraryOpen); break;
                case Cmd.Dismiss: Dismiss(); break;
                case Cmd.Character:
                    if (gallery.focus >= 0)
                        gallery.Focus((gallery.focus+argument+gallery.cast.Length)%gallery.cast.Length);
                    else if (clicks >= 2) gallery.Focus(argument);
                    else gallery.SelectActor(argument);
                    break;
                case Cmd.View: gallery.Focus(gallery.focus < 0 ? gallery.Center : -1); break;
                case Cmd.Independent: gallery.SetIndependent(true); break;
                case Cmd.Synchronize: gallery.SetIndependent(false); break;
                case Cmd.InPlace: gallery.SetRoot(false);break;
                case Cmd.Travel: gallery.SetRoot(true);break;
                case Cmd.Play: gallery.TogglePlay();break;
                case Cmd.Repeat: gallery.ToggleLoop();break;
                case Cmd.Rate: gallery.CycleSpeed();break;
                case Cmd.Previous: gallery.Next(-1);break;
                case Cmd.Next: gallery.Next(1);break;
                case Cmd.StepBack: gallery.Step(-1);break;
                case Cmd.StepNext: gallery.Step(1);break;
                case Cmd.Visibility: SetHidden(!IsHidden);break;
                case Cmd.Reset: gallery.ResetView();break;
                case Cmd.Surface: if(clicks>=2)gallery.ResetView(); break;
            }
        }
        public void BeginScrub() { IsScrubbing=true; gallery.playing=false; }
        public void Scrub(float ratio) => gallery.Seek(gallery.Duration * Mathf.Clamp01(ratio));
        public void EndScrub() { IsScrubbing=false; }
        public void Drag(float degrees) { if(!IsLibraryOpen) gallery.Rotate(-degrees); }

        public void Hint(string tip)
        {
            if (hint) hint.text = tip ?? "";
        }

        public void Refresh()
        {
            var move = gallery.Selected;
            bool single=gallery.focus>=0;
            title.text=move.title;
            code.text=move.key;
            actionCount.text=gallery.index>=gallery.motions.Length-1 ? "T" : (gallery.index+1).ToString("00")+" / "+(gallery.motions.Length-1);
            viewText.text=single?"同屏":"单人";
            groupIcon.Set(single?Shape.Group:Shape.Solo);
            switcher.SetActive(single);
            subject.text=gallery.cast[gallery.Center].title;
            for (int i=0; i<labels.Length; i++)
            {
                labels[i].gameObject.SetActive(!single);
                if (nameplates == null || i >= nameplates.Length) continue;
                bool selected = gallery.independent && gallery.selectedActor == i;
                string actor = gallery.cast[i].title;
                nameplates[i].text = gallery.independent ? actor + "  ·  " + gallery.MotionAt(i).title : actor;
                nameplates[i].color = selected ? dark : ivory;
                plates[i].color = selected ? gold : new Color(.04f, .085f, .15f, .86f);
                labels[i].sizeDelta = new Vector2(gallery.independent ? 298 : 184, 54);
                labels[i].GetComponent<MotionPad>().hint = gallery.independent ?
                    "单击选中，双击单独查看" : "单独查看   " + (i+1);
            }
            for(int i=0;i<2;i++)
            {
                bool on=gallery.rootMotion == (i==1);
                motionStyles[i].gameObject.SetActive(on);
                motionLabels[i].color=on?dark:ivory;
                if (trackStyles == null || i >= trackStyles.Length) continue;
                bool active = (i == 0) == gallery.independent;
                trackStyles[i].gameObject.SetActive(active);
                trackLabels[i].color = active ? dark : ivory;
            }
            pause.Set(gallery.playing?Shape.Pause:Shape.Play);
            cycle.color=gallery.repeat?gold:muted;
            speed.text=gallery.Speed.ToString("0.##")+"×";
            previousFrame=-2;
            RefreshTime();
        }

        public void RefreshTime()
        {
            float t=Mathf.Clamp01(gallery.seconds/gallery.Duration);
            bar.anchorMax=new Vector2(t,1);
            head.anchorMin=head.anchorMax=new Vector2(t,.5f);
            int f=gallery.Frame;
            if(f==previousFrame)return;
            previousFrame=f;
            time.text=gallery.seconds.ToString("0.00")+"  /  "+gallery.Duration.ToString("0.00")+" s";
            frame.text=f.ToString("000")+"  /  "+gallery.Frames.ToString("000")+"  帧";
            readout.text=gallery.rootMotion?gallery.Distance.ToString("0.00")+" m":gallery.Clip.frameRate.ToString("0")+" FPS";
        }

        public void PlaceLabels()
        {
            if(gallery == null || gallery.focus>=0) return;
            for(int i=0;i<labels.Length;i++)
            {
                var person=gallery.cast[i];
                var v=gallery.galleryCamera.WorldToViewportPoint(person.animator.transform.position);
                var anchor=new Vector2(Mathf.Clamp(v.x,.10f,.90f), .194f);
                labels[i].anchorMin=labels[i].anchorMax=anchor;
            }
        }
        void LateUpdate()
        {
            if(!IsHidden) PlaceLabels();
        }
    }
}

