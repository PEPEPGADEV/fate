using System.Linq;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public class VmdlModelTests
    {
        // Hitboxes stay in source bone coordinates; the view applies FBX units once.
        [Test]
        public void Parse_ReadsNamedHitboxSetsAndTheirBoneBounds()
        {
            var model = VmdlModel.Parse(@"{ children = [ { _class = ""HitboxSet"" name = ""head"" children = [
                { _class = ""Hitbox"" parent_bone = ""Bip_Head"" hitbox_mins = [-1,-2,-3] hitbox_maxs = [4,5,6] } ] } ] }");
            Assert.AreEqual(1,model.Hitboxes.Count); Assert.AreEqual("head",model.Hitboxes[0].Set); Assert.AreEqual("Bip_Head",model.Hitboxes[0].Bone);
            Assert.AreEqual(new System.Numerics.Vector3(-1,-2,-3),model.Hitboxes[0].Min);
            Assert.AreEqual(new System.Numerics.Vector3(4,5,6),model.Hitboxes[0].Max);
        }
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
		{ _class = ""AttachmentList"" children = [
			{ _class = ""Attachment"" name = ""attach_sword1"" parent_bone = ""bone_014"" relative_origin = [ 105.0, 0.0, 0.0 ] relative_angles = [ 10.0, 20.0, 30.0 ] weight = 1.0 ignore_rotation = false },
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

            var a = m.Attachments.Single();
            Assert.That((a.Name, a.ParentBone, a.IgnoreRotation), Is.EqualTo(("attach_sword1", "bone_014", false)));
            Assert.That(a.Origin, Is.EqualTo(new System.Numerics.Vector3(105f, 0f, 0f)));
            Assert.That(a.Angles, Is.EqualTo(new System.Numerics.Vector3(10f, 20f, 30f)));
            Assert.That(m.Scale, Is.EqualTo(1.25f));
        }

        [Test]
        public void Parse_IgnoresHiddenNodesOnSecondaryExcludeByDefaultFalseMeshes()
        {
            const string vmdl = @"{ rootNode = { _class = ""RootNode"" children = [
                { _class = ""RenderMeshList"" children = [
                    { _class = ""RenderMeshFile"" name = ""lancer2"" filename = ""models/cu_chulain/vespa/vespa.fbx""
                      import_filter = { exclude_by_default = false exception_list = [ ] } },
                    { _class = ""RenderMeshFile"" name = ""lancer_no_gb"" filename = ""models/cu_chulain/vespa/vespa.fbx""
                      import_filter = { exclude_by_default = false exception_list = [ ""Mesh_harpoon"", ] } },
                ] },
            ] } }";
            var m = VmdlModel.Parse(vmdl);
            Assert.That(m.PrimaryMeshSource, Is.EqualTo("vespa.fbx"));
            Assert.That(m.HiddenNodes, Is.Empty);
        }

        [Test]
        public void Parse_DetectsAnimSmoothLoopChildren()
        {
            const string vmdl = @"{ rootNode = { _class = ""RootNode"" children = [
                { _class = ""AnimationList"" children = [
                    { _class = ""AnimFile"" name = ""walk_smooth"" looping = true
                      children = [ { _class = ""AnimSmoothLoop"" frames_from_start = 0 frames_from_end = 0 } ]
                      start_frame = 278 end_frame = 302 framerate = 32.0 },
                    { _class = ""AnimFile"" name = ""walk_plain"" looping = true start_frame = 243 end_frame = 269 framerate = 20.0 },
                ] },
            ] } }";
            var m = VmdlModel.Parse(vmdl);
            Assert.That(m.Clips, Has.Count.EqualTo(2));
            Assert.That(m.Clips[0].SmoothLoop, Is.True);
            Assert.That(m.Clips[1].SmoothLoop, Is.False);
        }

        [Test]
        public void Kv3_RejectsBrokenText()
        {
            Assert.Throws<System.FormatException>(() => Kv3.Parse("{ a = [ 1, 2 }"));
            Assert.Throws<System.FormatException>(() => Kv3.Parse("{ a = \"open }"));
        }
    }
}
