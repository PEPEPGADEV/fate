using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Fbt.Core.Tests
{
    /// <summary>
    /// Process-wide cache for static test fixtures (NPC KV files and baked Fuyuki nav grid) so
    /// 20+ test classes do not re-read, re-parse, and invalidate <see cref="HeroData"/> on every fixture.
    /// </summary>
    public static class TestData
    {
        static bool npcLoaded;
        static MapNavGrid fuyukiNav;

        public static void EnsureNpcLoaded()
        {
            if (npcLoaded) return;
            var files = Directory.GetFiles("Assets/Data/Resources/npc", "*.kv.txt", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);
            foreach (string path in files)
                HeroData.Load(File.ReadAllText(path));
            npcLoaded = true;
        }

        public static MapNavGrid FuyukiNav()
        {
            if (fuyukiNav != null) return fuyukiNav;
            var asset = Resources.Load<TextAsset>("Maps/fuyuki.nav");
            Assert.IsNotNull(asset, "Missing Assets/Data/Resources/Maps/fuyuki.nav.bytes");
            var grid = new MapNavGrid();
            Assert.IsTrue(grid.TryLoadBytes(asset.bytes, out var err), err);
            fuyukiNav = grid;
            return fuyukiNav;
        }
    }
}
