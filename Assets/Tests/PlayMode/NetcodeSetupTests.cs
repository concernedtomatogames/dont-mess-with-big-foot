using System.Collections;
using NUnit.Framework;
using Unity.Entities;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace DontMess.Tests
{
    public class NetcodeSetupTests
    {
        [UnityTest]
        public IEnumerator HostStartsAndStopsWithoutEntitiesWorlds()
        {
            var holder = new GameObject("NetworkManager");
            var transport = holder.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 7790);
            var manager = holder.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport };

            Assert.IsTrue(manager.StartHost());
            yield return null;
            Assert.IsTrue(manager.IsListening);
            Assert.AreEqual(1, manager.ConnectedClientsIds.Count);
            // Netcode 3 brings Entities along. We don't use it, so nothing of it may run every frame.
            Assert.AreEqual(0, World.All.Count);

            manager.Shutdown();
            yield return null;
            Assert.IsFalse(manager.IsListening);
            Object.Destroy(holder);
        }
    }
}
