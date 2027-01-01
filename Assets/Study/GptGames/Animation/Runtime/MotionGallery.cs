using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace GptGames.MotionAtlas
{
    // This scene owns only its three Playables. It never changes Time.timeScale or project settings.
    [DisallowMultipleComponent]
    public sealed class MotionGallery : MonoBehaviour
    {
        [Serializable]
        public sealed class Motion
        {
            public string title;
            public string key;
            public int group;
            public AnimationClip inPlace, travelling;
            public AnimationClip Choose(bool rm) => rm ? travelling : inPlace;
        }

        // Each performer keeps their own clip and timestamp. In sync mode all use the same track.
        [Serializable]
        public sealed class Track
        {
            [Min(0)] public int index;
            [Min(0)] public float seconds;
        }

        [Serializable]
        public sealed class Performer
        {
            public string title;
            public Track track = new Track();
            public Transform station;
            public Animator animator;
            public Transform shadow;
            public GameObject sword, shield, tool, lantern;
            [NonSerialized] public PlayableGraph graph;
            [NonSerialized] public AnimationClipPlayable playable;

            public void Stop()
            {
                if (graph.IsValid()) graph.Destroy();
            }

            public void Equip(string key)
            {
                bool isShield = key.Contains("Shield");
                if (sword) sword.SetActive(key.StartsWith("Sword_",StringComparison.Ordinal) || isShield);
                if (shield) shield.SetActive(isShield);
                if (tool) tool.SetActive(key == "TreeChopping_Loop");
                if (lantern) lantern.SetActive(key == "Idle_Lantern_Loop");
            }

            public void Bind(AnimationClip clip, bool rootMotion, string key)
            {
                Stop();
                Equip(key);
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = rootMotion;
                graph = PlayableGraph.Create("Motion Atlas · " + animator.name);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "Humanoid", animator);
                playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetApplyFootIK(false);
                output.SetSourcePlayable(playable);
                graph.Play();
            }

            public void Seek(float t)
            {
                // Rewind before sampling the delta. Jumping directly to t would lose the root path.
                playable.SetTime(0);
                graph.Evaluate(0);
                animator.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                graph.Evaluate(t);
            }
        }

        public Camera galleryCamera;
        public Transform vista, terrace;
        public Renderer[] paving;
        MaterialPropertyBlock edge;
        static readonly int EdgeProperty = Shader.PropertyToID("_Edge");
        public MotionConsole controls;
        public Motion[] motions;
        public Performer[] cast;
        [Tooltip("Use one track per performer. Disable to compare the same motion on all three avatars.")]
        public bool independent = true;
        public Track shared = new Track();
        [Range(0, 2)] public int selectedActor;
        [Tooltip("-1 shows all performers. Otherwise only this performer is shown.")]
        public int focus = -1;
        public bool rootMotion;
        public bool repeat = true;
        public bool playing = true;
        [Range(0, 4)] public int speedStep = 2;
        static readonly float[] Speeds = { .25f, .5f, 1f, 1.5f, 2f };
        static readonly float[] Angles = { 137f, 158f, 205f };
        public int Center => focus >= 0 ? focus : independent ? selectedActor : 1;
        public Track TrackAt(int i) => independent ? cast[i].track : shared;
        public Motion MotionAt(int i) => motions[TrackAt(i).index];
        Track Current => TrackAt(Center);
        public int index => Current.index;
        public float seconds => Current.seconds;
        public Motion Selected => motions[index];
        public AnimationClip Clip => Selected.Choose(rootMotion);
        static float Length(AnimationClip clip) => Mathf.Max(.0001f, clip.length);
        public float Duration => Length(Clip);
        public float Speed => Speeds[speedStep];
        public int Frames => Mathf.RoundToInt(Duration * Clip.frameRate);
        public int Frame => Mathf.RoundToInt(seconds * Clip.frameRate);
        public float Distance => cast[Center].animator.transform.localPosition.magnitude;
        [NonSerialized] public float yaw, zoom = 1;
        int lastWidth, lastHeight;
        bool ready;

        void Start()
        {
            if (motions == null || motions.Length == 0 || cast == null || cast.Length != 3 || !galleryCamera)
            {
                Debug.LogError("Motion Gallery needs the stage camera, three performers and the motion list.", this);
                enabled = false;
                return;
            }
            foreach (var a in cast)
            {
                if (a == null || !a.animator || !a.station)
                {
                    Debug.LogError("Motion Gallery has an incomplete performer.", this);
                    enabled = false;
                    return;
                }
                a.track.index = Mathf.Clamp(a.track.index, 0, motions.Length-1);
            }
            shared.index = Mathf.Clamp(shared.index, 0, motions.Length-1);
            focus = Mathf.Clamp(focus, -1, cast.Length-1);
            if (independent && rootMotion && focus < 0) focus = selectedActor;
            if (controls) controls.Connect(this);
            Rebind();
            ready = true;
        }

        void OnEnable()
        {
            if (ready) Rebind();
        }

        void OnDisable()
        {
            if (cast != null) foreach (var a in cast) a?.Stop();
        }

        void Bind(int i)
        {
            var person = cast[i];
            if (!person.station.gameObject.activeSelf) return;
            var track = TrackAt(i);
            var motion = MotionAt(i);
            var clip = motion.Choose(rootMotion);
            track.seconds = Mathf.Clamp(track.seconds, 0, Length(clip));
            person.Bind(clip, rootMotion, motion.key);
            person.Seek(track.seconds);
        }

        void Rebind()
        {
            foreach (var person in cast) person.Stop();
            Layout();
            for (int i = 0; i < cast.Length; i++) Bind(i);
            Align();
            if (controls) controls.Refresh();
        }

        public void Layout()
        {
            for (int i = 0; i < cast.Length; i++)
            {
                var person = cast[i];
                bool visible = focus < 0 || focus == i;
                person.station.gameObject.SetActive(visible);
                float x = focus < 0 ? (i - 1) * 2 : 0;
                float z = Mathf.Abs(x) < .1f ? -.24f : .43f;
                float angle = rootMotion || focus >= 0 ? 157 : Angles[i];
                // Reveal the face behind the shield in the default comparison.
                if (!rootMotion && MotionAt(i).key.Contains("Shield") && (focus >= 0 || independent))
                    angle = 127;
                person.station.SetLocalPositionAndRotation(new Vector3(x, .012f, z), Quaternion.Euler(0, angle + yaw, 0));
            }
        }

        public void Pick(int selection)
        {
            if (selection < 0 || selection >= motions.Length) return;
            Current.index = selection;
            Current.seconds = 0;
            playing = true;
            if (controls) controls.OpenLibrary(false);
            if (!independent) { Rebind(); return; }
            Layout();
            Bind(Center);
            Align();
            if (controls) controls.Refresh();
        }

        public void Next(int direction)
        {
            int total = motions.Length - 1; // Exclude the reference pose from the playlist.
            Pick(index >= total ? (direction > 0 ? 0 : total - 1) : (index + total + direction) % total);
        }

        public void SelectActor(int i)
        {
            if (i < 0 || i >= cast.Length) return;
            if (focus >= 0 || !independent) { Focus(i); return; }
            selectedActor = i;
            if (controls) controls.Refresh();
        }

        public void SetIndependent(bool value)
        {
            if (independent == value) return;
            if (!value)
            {
                shared.index = index;
                shared.seconds = seconds;
            }
            else if (focus < 0 && rootMotion) ChangeSource(false);
            independent = value;
            Rebind();
        }

        void ChangeSource(bool travel)
        {
            if (rootMotion == travel) return;
            // Preserve phase even if the two source clips have different lengths.
            void Remap(Track t)
            {
                var m = motions[t.index];
                t.seconds *= Length(m.Choose(travel)) / Length(m.Choose(rootMotion));
            }
            Remap(shared);
            foreach (var a in cast) Remap(a.track);
            rootMotion = travel;
        }

        public void SetRoot(bool value)
        {
            if (rootMotion == value) return;
            // Three unrelated root paths would quickly leave the frame. Follow just the selected one.
            if (value && independent && focus < 0)
            {
                focus = selectedActor;
                yaw = 0; zoom = 1;
            }
            ChangeSource(value);
            Rebind();
        }

        public void Focus(int id)
        {
            if (id < -1 || id >= cast.Length) return;
            if (id >= 0) selectedActor = id;
            if (id < 0 && independent) ChangeSource(false);
            focus = id;
            yaw = 0; zoom = 1;
            Rebind();
        }

        public void Rotate(float degrees)
        {
            yaw = Mathf.Repeat(yaw + degrees + 180, 360) - 180;
            Layout();
            Align();
        }

        public void Magnify(float amount)
        {
            zoom = Mathf.Clamp(zoom + amount, .81f, focus >= 0 ? 1.52f : 1.17f);
            Align();
        }

        public void ResetView()
        {
            yaw = 0;
            zoom = 1;
            Layout();
            Align();
        }

        public void Seek(float time, bool pause = true)
        {
            if (pause) playing = false;
            Current.seconds = Mathf.Clamp(time, 0, Duration);
            for (int i = 0; i < cast.Length; i++)
                if (TrackAt(i) == Current && cast[i].graph.IsValid()) cast[i].Seek(seconds);
            Align();
            if (controls) controls.Refresh();
        }

        public void Step(int direction) => Seek((Frame + direction) / Clip.frameRate);
        public void TogglePlay()
        {
            if (!playing)
            {
                for (int i = 0; i < cast.Length; i++)
                {
                    var a = cast[i];
                    if (!a.graph.IsValid()) continue;
                    var track = TrackAt(i);
                    if (track.seconds < Length(MotionAt(i).Choose(rootMotion)) - .0001f) continue;
                    if (!independent) { Seek(0); break; }
                    track.seconds = 0;
                    a.Seek(0);
                }
                Align();
            }
            playing = !playing;
            if (controls) controls.Refresh();
        }

        public void CycleSpeed()
        {
            speedStep = (speedStep + 1) % Speeds.Length;
            if (controls) controls.Refresh();
        }

        public void ToggleLoop() { repeat = !repeat; if (controls) controls.Refresh(); }

        public void Align()
        {
            var person = cast[Center];
            var delta = person.animator.transform.position - person.station.position;
            var plane = new Vector3(delta.x,0,delta.z);
            // Keep the first part of the stride visible against the inlaid origin markers.
            var offset = plane - Vector3.ClampMagnitude(plane, focus >= 0 ? .24f : .34f);
            offset.y = Mathf.Max(0f,delta.y - .11f);
            var eye = new Vector3(0, 1.99f, -5.95f);
            float aspect = galleryCamera.aspect;
            float field = Mathf.Max(1, 1.77f/aspect);
            if (focus >= 0) field = .89f * Mathf.Max(1f, .99f/aspect);
            field /= Mathf.Max(zoom, .1f);
            var t = galleryCamera.transform;
            t.SetPositionAndRotation(eye+offset, Quaternion.LookRotation(new Vector3(0,focus >= 0 ? .69f : .738f,-.24f) - eye));
            float halfSlope = .284f * field;
            galleryCamera.fieldOfView = Mathf.Atan(halfSlope) * 2 * Mathf.Rad2Deg;
            const float depth = 58;
            float screenHeight = 2*depth*halfSlope;
            float screenWidth = screenHeight*aspect;
            float height = Mathf.Max(screenHeight*.694f, screenWidth/2.78f);
            vista.localScale = new Vector3(Mathf.Max(screenWidth*1.005f,height*2.53f),height,1);
            vista.localPosition = new Vector3(0, screenHeight*.501f-height*.5f,depth);
            terrace.position = new Vector3(offset.x,0,offset.z);
            terrace.localScale = new Vector3(Mathf.Max(1f,aspect/1.78f)*Mathf.Min(1,field),1,1);
            if (paving != null && paving.Length != 0)
            {
                edge ??= new MaterialPropertyBlock();
                edge.SetVector(EdgeProperty, new Vector4(offset.x, offset.z, 1 / terrace.localScale.x, 1));
                foreach (var surface in paving)
                    if (surface) surface.SetPropertyBlock(edge);
            }
            foreach (var a in cast)
            {
                if (!a.station.gameObject.activeSelf || !a.shadow) continue;
                Vector3 p = a.animator.transform.position;
                a.shadow.position = new Vector3(p.x,.009f,p.z);
                a.shadow.localScale = new Vector3(1.44f,1.04f,1)*Mathf.Clamp(1-p.y*.60f,.22f,1);
            }
            HangLanterns();
            lastWidth = Screen.width;
            lastHeight = Screen.height;
        }

        // Keep the lamp suspended below the grip while the hand turns.
        public void HangLanterns()
        {
            foreach (var a in cast)
            {
                if (!a.lantern || !a.lantern.activeInHierarchy) continue;
                float sway = a.graph.IsValid() ? 3.5f * Mathf.Sin((float)a.playable.GetTime() * 3.5f) : 0;
                a.lantern.transform.rotation = a.station.rotation * Quaternion.Euler(0,0,sway);
            }
        }

        bool Advance(Track track, int actor, float dt)
        {
            float duration = Length(motions[track.index].Choose(rootMotion));
            if (!repeat && track.seconds >= duration) return false;
            float next = track.seconds + dt;
            bool end = next >= duration;
            track.seconds = !end ? next : repeat ? Mathf.Repeat(next, duration) : duration;
            // Only a single clock advances in sync mode. All three graphs sample that clock.
            int start = actor < 0 ? 0 : actor;
            int limit = actor < 0 ? cast.Length : actor + 1;
            for (int i = start; i < limit; i++)
            {
                var a = cast[i];
                if (!a.graph.IsValid()) continue;
                if (end) a.Seek(track.seconds);
                else a.graph.Evaluate(dt);
            }
            return repeat || !end;
        }

        void Update()
        {
            if (!ready) return;
            var k = Keyboard.current;
            if (controls && k != null && k.escapeKey.wasPressedThisFrame)
                controls.Dismiss();
            else if (controls && k != null && k.tabKey.wasPressedThisFrame) controls.OpenLibrary(!controls.IsLibraryOpen);
            if (controls && controls.IsLibraryOpen) return;
            if (k != null)
            {
                if (k.spaceKey.wasPressedThisFrame) TogglePlay();
                if (k.leftArrowKey.wasPressedThisFrame) Next(-1);
                if (k.rightArrowKey.wasPressedThisFrame) Next(1);
                if (k.commaKey.wasPressedThisFrame) Step(-1);
                if (k.periodKey.wasPressedThisFrame) Step(1);
                if (k.gKey.wasPressedThisFrame) SetIndependent(!independent);
                if (k.rKey.wasPressedThisFrame) SetRoot(!rootMotion);
                if (k.lKey.wasPressedThisFrame) ToggleLoop();
                if (k.sKey.wasPressedThisFrame) CycleSpeed();
                if (k.digit1Key.wasPressedThisFrame) Focus(0);
                if (k.digit2Key.wasPressedThisFrame) Focus(1);
                if (k.digit3Key.wasPressedThisFrame) Focus(2);
                if (k.digit0Key.wasPressedThisFrame) Focus(-1);
                if (k.homeKey.wasPressedThisFrame) ResetView();
                if (controls && k.hKey.wasPressedThisFrame && !k.escapeKey.wasPressedThisFrame) controls.SetHidden(!controls.IsHidden);
            }
            if (Mouse.current != null)
            {
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scroll)>.001f) Magnify(Mathf.Sign(scroll)*.07f);
            }
            if (lastWidth!=Screen.width || lastHeight!=Screen.height) Align();
            if (!playing || (controls && controls.IsScrubbing)) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime,.1f) * Speed;
            if (independent)
            {
                playing = false;
                for (int i = 0; i < cast.Length; i++)
                    if (cast[i].graph.IsValid()) playing |= Advance(cast[i].track, i, dt);
            }
            else playing = Advance(shared, -1, dt);

            if (rootMotion) Align();
            else HangLanterns();
            if (!controls) return;
            if (playing) controls.RefreshTime();
            else controls.Refresh();
        }
    }
}

