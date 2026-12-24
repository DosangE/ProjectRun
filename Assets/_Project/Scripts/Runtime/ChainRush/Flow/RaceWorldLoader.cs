using System;
using System.Collections;
using ProtoHarness.ChainRush.Race;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProtoHarness.ChainRush.Flow
{
    // One load per instance. The caller owns Scene, including a copy whose assembler refused its setup.
    public sealed class RaceWorldLoader
    {
        private readonly string racer;
        private readonly UnityEngine.Object context;
        private LoadSceneMode mode;
        private bool started;
        // RaceLaunch holds one request. Release ownership in Awake, before any sceneLoaded listener
        // can post the next request and cancel this load in the same frame.
        private static RaceWorldLoader pendingOwner;

        internal static void RequestTaken() => pendingOwner = null;

        public RaceWorldLoader() : this("the racer", null) { }

        internal RaceWorldLoader(string racer, UnityEngine.Object context)
        {
            this.racer = racer;
            this.context = context;
        }

        public bool Succeeded => World != null;
        public RaceWorld World { get; private set; }
        public Scene Scene { get; private set; }
        public string Error { get; private set; }

        public IEnumerator Load(RaceSetup setup, LoadSceneParameters how)
        {
            if (started) throw new InvalidOperationException("RaceWorldLoader: use a new loader for each world.");
            started = true;
            mode = how.loadSceneMode;
            RaceLaunch.Request(setup);
            pendingOwner = this;
            SceneManager.sceneLoaded += Loaded;
            AsyncOperation load;
            try
            {
                load = SceneManager.LoadSceneAsync(RaceLaunch.RaceScene, how);
            }
            catch (Exception e)
            {
                Debug.LogException(e, context);
                load = null;
            }
            if (load == null)
            {
                Fail($"could not load a copy of the scene '{RaceLaunch.RaceScene}' for {racer}. Is it in the build's scene list?");
                yield break;
            }
            yield return load;
            if (Error != null) yield break;
            SceneManager.sceneLoaded -= Loaded;
            if (!Scene.IsValid() || !Scene.isLoaded)
            {
                Fail($"the sceneLoaded event did not supply {racer}'s world.");
                yield break;
            }
            if (pendingOwner == this)
            {
                Fail($"the world loaded for {racer} did not take its race setup.");
                yield break;
            }
            RaceWorld world;
            try
            {
                world = RaceWorld.FromScene(Scene);
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
            {
                Debug.LogException(e, context);
                Error = $"the scene loaded for {racer} is not a race world.";
                yield break;
            }
            RaceAssembler assembler = AssemblerOf(Scene);
            if (assembler == null || !assembler.IsLaunched || !assembler.enabled || !world.Game.enabled)
            {
                Error = $"the world loaded for {racer} did not assemble itself (see its error before this).";
                yield break;
            }
            World = world;
        }

        private void Loaded(Scene scene, LoadSceneMode loadedMode)
        {
            if (loadedMode != mode || scene.name != RaceLaunch.RaceScene) return;
            Scene = scene;
            SceneManager.sceneLoaded -= Loaded;
        }

        private static RaceAssembler AssemblerOf(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                RaceAssembler found = root.GetComponentInChildren<RaceAssembler>(true);
                if (found != null) return found;
            }
            return null;
        }

        public void Cancel()
        {
            if (started && !Succeeded && Error == null) Fail($"loading the world for {racer} was cancelled.");
        }

        private void Fail(string reason)
        {
            Error = reason;
            SceneManager.sceneLoaded -= Loaded;
            if (pendingOwner != this) return;
            pendingOwner = null;
            if (RaceLaunch.HasPending) RaceLaunch.Clear();
        }
    }
}
