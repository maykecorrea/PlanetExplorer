using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetDiscover.Tests.VaelMora.PlayMode
{
    /// <summary>Cena de boot: o GameAudioManager (BootstrapGlobal) não pode lançar MissingComponentException e deve deixar exatamente 1 AudioListener ativo.</summary>
    public sealed class VaelMoraBootAudioTests
    {
        [UnityTest, Timeout(240000)]
        public IEnumerator BootScene_NoMissingComponentException_SingleActiveAudioListener()
        {
            var bad = new List<string>();
            void Hook(string cond, string stack, LogType t) { if (cond.Contains("MissingComponentException") || cond.Contains("no 'AudioListener' attached")) bad.Add(cond); }
            Application.logMessageReceived += Hook;
            LogAssert.ignoreFailingMessages = true; // a cena de boot tem outros logs alheios ao áudio; aqui só o áudio importa
            try
            {
                SceneManager.LoadScene("PlanetDiscover", LoadSceneMode.Single);
                for (int i = 0; i < 90; i++) yield return null;
                GameAudioManager.EnsureGlobal();
                yield return null;
                var active = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(l => l.enabled);
                Assert.AreEqual(1, active, "exatamente 1 AudioListener ativo na cena de boot");
                Assert.IsEmpty(bad, "sem MissingComponentException de áudio: " + string.Join(" | ", bad));
            }
            finally { Application.logMessageReceived -= Hook; LogAssert.ignoreFailingMessages = false; }
        }
    }
}
