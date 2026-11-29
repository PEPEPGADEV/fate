// Created by ChatGPT/Codex.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Fbt.Tools;
using NUnit.Framework;

namespace Fbt.View.Tests
{
    public sealed class VfxTextureDependencyTests
    {
        static readonly Type ImporterType = typeof(ApiIndexGenerator).Assembly.GetType("Fbt.Tools.VfxImporter", throwOnError: true);
        static readonly MethodInfo ResolveGltfBaseColorUriMethod =
            ImporterType.GetMethod("ResolveGltfBaseColorUri", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
        static readonly MethodInfo TextureDependenciesMethod =
            ImporterType.GetMethod("TextureDependencies", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);

        [TestCase("C_OP_RenderSprites", "materials/particle/base_sprite.vtex")]
        [TestCase("C_OP_RenderTrails", "materials/particle/base_trail.vtex")]
        [TestCase("C_OP_RenderRopes", "materials/particle/base_trail.vtex")]
        public void OmittedTexture_UsesTheSameDefaultAsTheRenderer(string renderer, string expected)
        {
            CollectionAssert.AreEqual(new[] { expected }, Dependencies("{ m_Renderers = [ { _class = \"" + renderer + "\" } ] }"));
        }

        [Test]
        public void ExplicitTexture_ReplacesDefaultAndDeduplicatesTheReference()
        {
            CollectionAssert.AreEqual(new[] { "materials/example.vtex" }, Dependencies(@"{ m_Renderers = [
                { _class = ""C_OP_RenderSprites"" m_vecTexturesInput = [ { m_hTexture = resource:""materials/example.vtex"" } ] } ] }"));
        }

        [Test]
        public void DisabledRenderer_DoesNotAddAnUnusedDefault()
        {
            Assert.IsEmpty(Dependencies("{ m_Renderers = [ { _class = \"C_OP_RenderSprites\" m_bDisableOperator = true } ] }"));
        }

        [Test]
        public void GltfBaseColorUri_FollowsMaterialBaseColorTextureNotFirstImage()
        {
            const string gltf = @"{""images"":[{""uri"":""ti8_wyvernmount_fresnelwarprim.png""},{""uri"":""pig_specmask.png""},{""uri"":""pig_balloon_color.png""}],""materials"":[{""pbrMetallicRoughness"":{""baseColorTexture"":{""index"":2}}}],""textures"":[{""source"":0},{""source"":1},{""source"":2}]}";
            var uri = (string)ResolveGltfBaseColorUriMethod.Invoke(null, new object[] { gltf });
            Assert.AreEqual("pig_balloon_color.png", uri);
        }

        static string[] Dependencies(string source) =>
            ((IEnumerable<string>)TextureDependenciesMethod.Invoke(null, new object[] { source })).ToArray();
    }
}
