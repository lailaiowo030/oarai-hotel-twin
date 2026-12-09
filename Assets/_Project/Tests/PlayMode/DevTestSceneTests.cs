using System.Collections;
using System.Linq;
using NUnit.Framework;
using Oarai.Core;
using Oarai.Interaction;
using Oarai.World;
using UnityEngine;
using UnityEngine.TestTools;
using USceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Oarai.Tests
{
    /// <summary>Walks through the DevTest graybox: standing on the ground, automatic door, light switch, lift.</summary>
    public class DevTestSceneTests
    {
        IPlayerAvatar m_Avatar;

        [UnitySetUp]
        public IEnumerator LoadDevTest()
        {
            if (!Application.CanStreamedLevelBeLoaded("DevTest")) Assert.Ignore("DevTest is not in the build settings yet.");
            // Wait for the load to finish, so the previous test's scene (and its character) is gone first.
            var load = USceneManager.LoadSceneAsync("DevTest");
            while (!load.isDone) yield return null;
            yield return null;
            float t = 0f;
            HotelWorldManager world = null;
            while (!(Services.TryGet(out world) && world.IsReady && world.gameObject.scene.name == "DevTest") && t < 20f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.That(world != null && world.IsReady, "the DevTest world becomes ready");
            yield return new WaitForSeconds(0.5f);
            Assert.That(Services.TryGet(out m_Avatar), "the character registers itself");
        }

        [UnityTest]
        public IEnumerator CharacterStandsOnTheGround()
        {
            m_Avatar.Teleport(new Vector3(0f, 0.3f, -10f), 0f);
            yield return new WaitForSeconds(2f);
            Assert.That(m_Avatar.Position.y, Is.InRange(-0.1f, 0.3f));
            Assert.That(m_Avatar.IsGrounded, Is.True);
        }

        [UnityTest]
        public IEnumerator AutomaticDoorOpensWhenTheCharacterComesNear()
        {
            var door = Object.FindObjectsByType<DoorController>(FindObjectsSortMode.None).First(d => d.ObjectId == "dev-door-slide");
            m_Avatar.Teleport(new Vector3(20f, 0.05f, -10f), 0f);
            yield return new WaitForSeconds(1.5f);
            Assert.That(door.OpenAmount, Is.LessThan(0.05f), "closed while nobody is near");
            m_Avatar.Teleport(new Vector3(-1f, 0.05f, -5.6f), 0f);
            yield return new WaitForSeconds(1.6f);
            Assert.That(door.OpenAmount, Is.GreaterThan(0.9f));
        }

        [UnityTest]
        public IEnumerator SwitchTurnsTheLampsOff()
        {
            var sw = Object.FindObjectsByType<SwitchController>(FindObjectsSortMode.None).First(s => s.ObjectId == "dev-switch");
            var lamp = GameObject.Find("Lamp_0").GetComponentInChildren<Light>(true);
            sw.Set(false);
            yield return null;
            Assert.That(lamp.enabled, Is.False);
            sw.Set(true);
            yield return null;
            Assert.That(lamp.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator LiftTakesTheCharacterToTheUpperDeck()
        {
            var lift = Object.FindObjectsByType<ElevatorController>(FindObjectsSortMode.None).First(e => e.name == "LiftPanel_1F");
            var p = lift.transform.position;
            m_Avatar.Teleport(new Vector3(p.x, 0.05f, p.z - 0.8f), 0f);
            yield return new WaitForSeconds(0.5f);
            lift.RideTo(2);
            float t = 0f;
            yield return null;
            while (lift.Moving && t < 15f) { t += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(0.5f);
            Assert.That(m_Avatar.Position.y, Is.GreaterThan(3.6f));
        }
    }
}
