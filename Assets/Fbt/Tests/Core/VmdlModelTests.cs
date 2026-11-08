using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public class VmdlModelTests
    {
        // Trimmed from htyh2222.vmdl, same structure.
        const string Sample = @"<!-- kv3 encoding:text:version{e21c7f3c} format:modeldoc41:version{12fc9d44} -->
{
	rootNode = { _class = ""RootNode"" children = [
		{ _class = ""MaterialGroupList"" children = [
			{ _class = ""DefaultMaterialGroup"" remaps = [
				{ from = ""imported material 1.vmat"" to = ""materials/models/heroes/htyh2222/htyh_notrans.vmat"" },
			] },
		] },
		{ _class = ""ModelModifierList"" children = [
			{ _class = ""ModelModifier_ScaleAndMirror"" scale = 1.25 mirror_x = false },
		] },
		{ _class = ""RenderMeshList"" children = [
			{ _class = ""RenderMeshFile"" name = ""character"" import_scale = 1.0
			  import_filter = { exclude_by_default = false exception_list = [ ""Geoset_3"", ""Geoset_9"", ] } },
			{ _class = ""RenderMeshFile"" name = ""geoset3_mesh""
			  import_filter = { exclude_by_default = true exception_list = [ ""Geoset_3"", ] } },
		] },
		{ _class = ""AnimationList"" children = [
			{ _class = ""AnimFile"" name = ""stand"" children = [
				{ _class = ""AnimEvent"" event_class = ""AE_BODYGROUP_SET_VALUE"" event_frame = 0
				  event_keys = { bodygroup = ""geoset3"" value = 1 } },
			  ]
			  looping = true start_frame = 10 end_frame = 67 framerate = -1.0 // comment
			  source_filename = resource:""models/heroes/ikki/htyh2222.fbx"" },
			{ _class = ""AnimFile"" name = ""death"" looping = false start_frame = 110 end_frame = 188 fade_out_time = 0.1 },
		] },
		{ _class = ""BodyGroupList"" children = [
			{ _class = ""BodyGroup"" name = ""geoset3"" children = [
				{ _class = ""BodyGroupChoice"" name = ""hidden"" meshes = [ ] },
				{ _class = ""BodyGroupChoice"" name = ""visible"" meshes = [ ""geoset3_mesh"", ] },
			] },
		] },
	] }
}";

        [Test]
        public void Parse_ReadsClipsBodygroupsAndMaterials()
        {
            var m = VmdlModel.Parse(Sample);

            Assert.That(m.Clips, Has.Count.EqualTo(2));
            var stand = m.Clips[0];
            Assert.That((stand.Name, stand.StartFrame, stand.EndFrame, stand.Looping), Is.EqualTo(("stand", 10, 67, true)));
            Assert.That(stand.Source, Is.EqualTo("htyh2222.fbx"));
            Assert.That(m.Clips[1].Looping, Is.False);
            Assert.That((stand.FadeIn, stand.FadeOut, m.Clips[1].FadeOut), Is.EqualTo((0.2f, 0.2f, 0.1f)), "vmdl default 0.2");

            Assert.That(stand.Bodygroups, Has.Count.EqualTo(1));
            Assert.That(stand.Bodygroups[0].Nodes, Is.EqualTo(new[] { "Geoset_3" }));
            Assert.That(stand.Bodygroups[0].Visible, Is.True);

            Assert.That(m.HiddenNodes, Is.EqualTo(new[] { "Geoset_3", "Geoset_9" }));
            Assert.That(m.Materials["imported material 1"], Is.EqualTo("htyh_notrans"));
            Assert.That(m.Scale, Is.EqualTo(1.25f));
        }

        [Test]
        public void Kv3_RejectsBrokenText()
        {
            Assert.Throws<System.FormatException>(() => Kv3.Parse("{ a = [ 1, 2 }"));
            Assert.Throws<System.FormatException>(() => Kv3.Parse("{ a = \"open }"));
        }
    }
}
