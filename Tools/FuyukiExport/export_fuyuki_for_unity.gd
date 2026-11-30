extends SceneTree
# Exports the baked Fuyuki scene (res://content/maps/fuyuki/fuyuki.tscn) from fate-standalone
# into a self-contained staging folder for the Unity importer (Temp/FuyukiExport).
# Read-only against fate-standalone!

const FUYUKI_SCENE := "res://content/maps/fuyuki/fuyuki.tscn"
const S := 0.01 / 0.0254 # 0.3937007874015748 (Godot 0.0254m/u -> Unity 0.01m/u)

var _out_dir := OS.get_environment("FBT_FUYUKI_STAGING") if not OS.get_environment("FBT_FUYUKI_STAGING").is_empty() else "Temp/FuyukiExport"

var _mesh_ids := {}
var _meshes := [] # Array of dictionaries describing surfaces -> written to meshes.bin
var _mat_ids := {}
var _materials := []
var _tex_ids := {}
var _textures := []
var _tex_meta := {} # tex_id -> {is_srgb, is_normal, is_point, clamp, uncompressed, flip_y}
var _shader_counts := {}
var _node_count := 0
var _arena_tree_count := 0
var _outskirts_tree_count := 0
var _light_count := 0
var _surface_total := 0
var _mesh_bin: FileAccess


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var t0 := Time.get_ticks_msec()
	DirAccess.make_dir_recursive_absolute(_out_dir + "/textures")

	var packed := load(FUYUKI_SCENE) as PackedScene
	if packed == null:
		push_error("export_fuyuki_for_unity: failed to load " + FUYUKI_SCENE)
		quit(1)
		return

	var map_root := packed.instantiate() as Node3D
	if map_root == null:
		push_error("export_fuyuki_for_unity: root is not Node3D")
		quit(1)
		return
	root.add_child(map_root)

	# Let NoiseTexture2D and procedural resources generate
	await process_frame
	await process_frame
	await process_frame

	_mesh_bin = FileAccess.open(_out_dir + "/meshes.bin", FileAccess.WRITE)
	if _mesh_bin == null:
		push_error("export_fuyuki_for_unity: cannot open meshes.bin for write")
		quit(1)
		return
	_mesh_bin.store_buffer("FMSH".to_ascii_buffer())
	_mesh_bin.store_32(1)
	var count_pos := _mesh_bin.get_position()
	_mesh_bin.store_32(0) # placeholder for mesh count

	var arena_walk := _read_walk_rect(map_root)
	var layers_out := []
	var layer_names := [
		"ArenaBase",
		"Relief",
		"River",
		"CityDress",
		"Trees",
		"OutskirtsPort",
		"ZonesExtra",
		"StreetLamps",
	]

	for lname in layer_names:
		var layer_node := map_root.get_node_or_null(lname)
		if layer_node == null:
			push_warning("Missing layer: " + lname)
			continue
		var exported := _export_node(layer_node, lname, arena_walk)
		layers_out.append(exported)

	# Update mesh count in meshes.bin
	var end_pos := _mesh_bin.get_position()
	_mesh_bin.seek(count_pos)
	_mesh_bin.store_32(_meshes.size())
	_mesh_bin.seek(end_pos)
	_mesh_bin.close()

	# Save textures after all materials have registered their metadata
	_save_all_textures()

	# Root metadata
	var manifest := {
		"scale_factor": S,
		"walk": _to_json_val(map_root.get_meta("walk", [])),
		"zones": _to_json_val(map_root.get_meta("zones", {})),
		"spawns": _to_json_val(map_root.get_meta("spawns", {})),
		"trees_meta": _to_json_val(map_root.get_meta("trees", [])),
		"nav_header": _to_json_val(map_root.get_meta("nav_header", {})),
		"layers": layers_out,
	}

	_write_json(_out_dir + "/manifest.json", manifest)
	_write_json(_out_dir + "/materials.json", _materials)
	_write_json(_out_dir + "/textures.json", _textures)

	print("export_fuyuki_for_unity: done in %d ms | layers=%d nodes=%d meshes=%d surfaces=%d materials=%d textures=%d arena_trees=%d outskirts_trees=%d lights=%d" % [
		Time.get_ticks_msec() - t0, layers_out.size(), _node_count, _meshes.size(), _surface_total,
		_materials.size(), _textures.size(), _arena_tree_count, _outskirts_tree_count, _light_count
	])
	print("shaders: ", JSON.stringify(_shader_counts))

	map_root.free()
	quit(0)


func _read_walk_rect(map_root: Node3D) -> Rect2:
	var w: Array = map_root.get_meta("walk", [-8192.0, -1600.0, 8000.0, 7232.0])
	if w.size() >= 4:
		var x0 := float(w[0])
		var y0 := float(w[1])
		var x1 := float(w[2])
		var y1 := float(w[3])
		return Rect2(x0, y0, x1 - x0, y1 - y0)
	return Rect2(-8192.0, -1600.0, 16192.0, 8832.0)


func _export_node(node: Node, layer_name: String, arena_walk: Rect2) -> Dictionary:
	_node_count += 1
	var d := {
		"name": str(node.name),
		"visible": true,
	}
	if node is Node3D:
		var n3 := node as Node3D
		d["visible"] = n3.visible
		d["transform"] = _xf_to_unity_array(n3.transform)
	else:
		d["transform"] = [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0]

	if node is MeshInstance3D:
		var mi := node as MeshInstance3D
		if mi.mesh != null:
			var surf_ov := []
			var sc := mi.mesh.get_surface_count()
			var mat_hints := []
			for s in sc:
				var ov := mi.get_surface_override_material(s)
				var mat := ov if ov != null else mi.mesh.surface_get_material(s)
				if ov == null and mi.material_override != null:
					mat = mi.material_override
				var mid := _register_material(mat)
				surf_ov.append(mid)
				mat_hints.append(_uv_hint_for_material(mat))
			d["kind"] = "mesh"
			d["mesh_id"] = _register_mesh(mi.mesh, mat_hints)
			d["materials"] = surf_ov
			d["cast_shadow"] = int(mi.cast_shadow)
		else:
			d["kind"] = "node"
	elif node is MultiMeshInstance3D:
		var mmi := node as MultiMeshInstance3D
		var mm := mmi.multimesh
		if mm != null and mm.mesh != null:
			var sc := mm.mesh.get_surface_count()
			var surf_mats := []
			var mat_hints := []
			for s in sc:
				var mat := mmi.material_override if mmi.material_override != null else mm.mesh.surface_get_material(s)
				surf_mats.append(_register_material(mat))
				mat_hints.append(_uv_hint_for_material(mat))
			d["kind"] = "multimesh"
			d["mesh_id"] = _register_mesh(mm.mesh, mat_hints)
			d["materials"] = surf_mats
			d["cast_shadow"] = int(mmi.cast_shadow)
			d["use_colors"] = mm.use_colors
			d["is_arena_tree"] = _is_arena_tree_node(mmi, layer_name)
			var insts := []
			var is_arena: bool = d["is_arena_tree"]
			var buf := mm.buffer
			var stride := 12 + (4 if mm.use_colors else 0) + (4 if mm.use_custom_data else 0)
			var use_buf := buf.size() >= mm.instance_count * stride and mm.instance_count > 0
			for i in mm.instance_count:
				var ixf: Transform3D
				var col := Color(1, 1, 1, 1)
				if use_buf:
					var off := i * stride
					ixf = Transform3D(
						Basis(
							Vector3(buf[off + 0], buf[off + 4], buf[off + 8]),
							Vector3(buf[off + 1], buf[off + 5], buf[off + 9]),
							Vector3(buf[off + 2], buf[off + 6], buf[off + 10])
						),
						Vector3(buf[off + 3], buf[off + 7], buf[off + 11])
					)
					if mm.use_colors:
						col = Color(buf[off + 12], buf[off + 13], buf[off + 14], buf[off + 15])
				else:
					ixf = mm.get_instance_transform(i)
					if mm.use_colors:
						col = mm.get_instance_color(i)
				insts.append({
					"t": _xf_to_unity_array(ixf),
					"c": [col.r, col.g, col.b, col.a],
				})
				if is_arena:
					_arena_tree_count += 1
				else:
					_outskirts_tree_count += 1
			d["instances"] = insts
		else:
			d["kind"] = "node"
	elif node is OmniLight3D:
		var ol := node as OmniLight3D
		_light_count += 1
		d["kind"] = "omni_light"
		d["color"] = [ol.light_color.r, ol.light_color.g, ol.light_color.b, ol.light_color.a]
		d["energy"] = ol.light_energy
		d["range"] = ol.omni_range * S
		d["shadow_enabled"] = ol.shadow_enabled
	else:
		d["kind"] = "node"

	var children := []
	for child in node.get_children():
		children.append(_export_node(child, layer_name, arena_walk))
	if not children.is_empty():
		d["children"] = children
	return d


func _is_arena_tree_node(mmi: MultiMeshInstance3D, layer_name: String) -> bool:
	if layer_name != "Trees":
		return false
	var nm := str(mmi.name)
	# In fuyuki_trees.gd, ARENA_PREFIX := "t_" or arena_trees_*
	return nm.begins_with("t_") or nm.begins_with("arena_trees")


func _uv_hint_for_material(mat: Material) -> Dictionary:
	# Returns {flip_uv0, is_ground_blend, is_leaf}
	if mat is ShaderMaterial:
		var sm := mat as ShaderMaterial
		var sp := sm.shader.resource_path if sm.shader != null else ""
		var sname := sp.get_file()
		if sname == "fuyuki_ground.gdshader" or sname == "terrain.gdshader":
			return {"flip_uv0": false, "is_ground_blend": true, "is_leaf": false}
		if sname == "fuyuki_leaf.gdshader":
			return {"flip_uv0": true, "is_ground_blend": false, "is_leaf": true}
		if sname == "fuyuki_shopfront.gdshader":
			return {"flip_uv0": false, "is_ground_blend": false, "is_leaf": false}
		return {"flip_uv0": true, "is_ground_blend": false, "is_leaf": false}
	return {"flip_uv0": true, "is_ground_blend": false, "is_leaf": false}


func _register_mesh(mesh: Mesh, mat_hints: Array) -> int:
	# Key includes mesh RID + UV hint signature so two materials with incompatible UV rules don't share raw vertex flags
	var sig := ""
	for h in mat_hints:
		sig += "%d%d%d," % [1 if h["flip_uv0"] else 0, 1 if h["is_ground_blend"] else 0, 1 if h["is_leaf"] else 0]
	var key := "%d_%s" % [mesh.get_rid().get_id(), sig]
	if _mesh_ids.has(key):
		return _mesh_ids[key]

	var id := _meshes.size()
	_mesh_ids[key] = id
	_meshes.append(id)

	var sc := mesh.get_surface_count()
	_surface_total += sc
	_mesh_bin.store_32(sc)

	for s in sc:
		var hint: Dictionary = mat_hints[s] if s < mat_hints.size() else {"flip_uv0": true, "is_ground_blend": false, "is_leaf": false}
		var flip_uv0: bool = hint["flip_uv0"]
		var is_leaf: bool = hint["is_leaf"]

		var arrays := mesh.surface_get_arrays(s)
		var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX] if arrays.size() > Mesh.ARRAY_VERTEX and arrays[Mesh.ARRAY_VERTEX] != null else PackedVector3Array()
		var norms: PackedVector3Array = arrays[Mesh.ARRAY_NORMAL] if arrays.size() > Mesh.ARRAY_NORMAL and arrays[Mesh.ARRAY_NORMAL] != null else PackedVector3Array()
		var tans: PackedFloat32Array = arrays[Mesh.ARRAY_TANGENT] if arrays.size() > Mesh.ARRAY_TANGENT and arrays[Mesh.ARRAY_TANGENT] != null else PackedFloat32Array()
		var uv0: PackedVector2Array = arrays[Mesh.ARRAY_TEX_UV] if arrays.size() > Mesh.ARRAY_TEX_UV and arrays[Mesh.ARRAY_TEX_UV] != null else PackedVector2Array()
		var uv1: PackedVector2Array = arrays[Mesh.ARRAY_TEX_UV2] if arrays.size() > Mesh.ARRAY_TEX_UV2 and arrays[Mesh.ARRAY_TEX_UV2] != null else PackedVector2Array()
		var custom0: PackedFloat32Array = arrays[Mesh.ARRAY_CUSTOM0] if arrays.size() > Mesh.ARRAY_CUSTOM0 and arrays[Mesh.ARRAY_CUSTOM0] != null else PackedFloat32Array()
		var colors: PackedColorArray = arrays[Mesh.ARRAY_COLOR] if arrays.size() > Mesh.ARRAY_COLOR and arrays[Mesh.ARRAY_COLOR] != null else PackedColorArray()
		var indices: PackedInt32Array = arrays[Mesh.ARRAY_INDEX] if arrays.size() > Mesh.ARRAY_INDEX and arrays[Mesh.ARRAY_INDEX] != null else PackedInt32Array()

		var vcount := verts.size()
		var has_norms := norms.size() == vcount
		var has_tans := tans.size() == vcount * 4
		var has_uv0 := uv0.size() == vcount
		var has_uv1 := uv1.size() == vcount
		var has_custom0 := custom0.size() == vcount * 4
		var has_colors := colors.size() == vcount

		var icount := indices.size() if not indices.is_empty() else vcount
		var mask := 0
		if has_norms: mask |= 1
		if has_tans: mask |= 2
		if has_uv0: mask |= 4
		if has_uv1: mask |= 8
		if has_custom0: mask |= 16
		if has_colors: mask |= 32

		_mesh_bin.store_32(vcount)
		_mesh_bin.store_32(icount)
		_mesh_bin.store_32(mask)

		# Positions (scaled & Z negated)
		var pos_buf := PackedFloat32Array()
		pos_buf.resize(vcount * 3)
		for i in vcount:
			var v := verts[i]
			pos_buf[i * 3] = v.x * S
			pos_buf[i * 3 + 1] = v.y * S
			pos_buf[i * 3 + 2] = -v.z * S
		_mesh_bin.store_buffer(pos_buf.to_byte_array())

		if has_norms:
			var n_buf := PackedFloat32Array()
			n_buf.resize(vcount * 3)
			for i in vcount:
				var n := norms[i]
				n_buf[i * 3] = n.x
				n_buf[i * 3 + 1] = n.y
				n_buf[i * 3 + 2] = -n.z
			_mesh_bin.store_buffer(n_buf.to_byte_array())

		if has_tans:
			var t_buf := PackedFloat32Array()
			t_buf.resize(vcount * 4)
			for i in vcount:
				t_buf[i * 4] = tans[i * 4]
				t_buf[i * 4 + 1] = tans[i * 4 + 1]
				t_buf[i * 4 + 2] = -tans[i * 4 + 2]
				t_buf[i * 4 + 3] = -tans[i * 4 + 3]
			_mesh_bin.store_buffer(t_buf.to_byte_array())

		if has_uv0:
			var u0_buf := PackedFloat32Array()
			u0_buf.resize(vcount * 2)
			for i in vcount:
				var u := uv0[i]
				u0_buf[i * 2] = u.x
				u0_buf[i * 2 + 1] = (1.0 - u.y) if flip_uv0 else u.y
			_mesh_bin.store_buffer(u0_buf.to_byte_array())

		if has_uv1:
			var u1_buf := PackedFloat32Array()
			u1_buf.resize(vcount * 2)
			for i in vcount:
				var u := uv1[i]
				if is_leaf:
					u1_buf[i * 2] = u.x * S
					u1_buf[i * 2 + 1] = u.y * S
				else:
					u1_buf[i * 2] = u.x
					u1_buf[i * 2 + 1] = u.y
			_mesh_bin.store_buffer(u1_buf.to_byte_array())

		if has_custom0:
			_mesh_bin.store_buffer(custom0.to_byte_array())

		if has_colors:
			var c_buf := PackedFloat32Array()
			c_buf.resize(vcount * 4)
			for i in vcount:
				var c := colors[i]
				c_buf[i * 4] = c.r
				c_buf[i * 4 + 1] = c.g
				c_buf[i * 4 + 2] = c.b
				c_buf[i * 4 + 3] = c.a
			_mesh_bin.store_buffer(c_buf.to_byte_array())

		# Keep Godot CW triangle winding (reflection z -> -z maps Godot CW directly to Unity CW)
		var idx_buf := PackedInt32Array()
		idx_buf.resize(icount)
		if not indices.is_empty():
			var tri_n := icount / 3
			for t in tri_n:
				idx_buf[t * 3] = indices[t * 3]
				idx_buf[t * 3 + 1] = indices[t * 3 + 1]
				idx_buf[t * 3 + 2] = indices[t * 3 + 2]
		else:
			var tri_n := icount / 3
			for t in tri_n:
				idx_buf[t * 3] = t * 3
				idx_buf[t * 3 + 1] = t * 3 + 1
				idx_buf[t * 3 + 2] = t * 3 + 2
		_mesh_bin.store_buffer(idx_buf.to_byte_array())

	return id


func _register_material(mat: Material) -> int:
	if mat == null:
		return -1
	var key := mat.get_rid().get_id()
	if _mat_ids.has(key):
		return _mat_ids[key]

	var id := _materials.size()
	_mat_ids[key] = id

	var info := {
		"id": id,
		"name": mat.resource_name,
	}

	if mat is StandardMaterial3D:
		var std := mat as StandardMaterial3D
		_shader_counts["StandardMaterial3D"] = _shader_counts.get("StandardMaterial3D", 0) + 1
		info["type"] = "standard"
		info["albedo_color"] = [std.albedo_color.r, std.albedo_color.g, std.albedo_color.b, std.albedo_color.a]
		info["albedo_texture"] = _register_texture(std.albedo_texture, true, false, false, false, false, false)
		info["roughness"] = std.roughness
		info["metallic"] = std.metallic
		info["metallic_specular"] = std.metallic_specular
		info["emission_enabled"] = std.emission_enabled
		info["emission"] = [std.emission.r, std.emission.g, std.emission.b, std.emission.a]
		info["emission_energy"] = std.emission_energy_multiplier
		info["emission_texture"] = _register_texture(std.emission_texture, true, false, false, false, false, false)
		info["cull_mode"] = int(std.cull_mode)
		info["transparency"] = int(std.transparency)
		info["alpha_scissor_threshold"] = std.alpha_scissor_threshold
		info["shading_mode"] = int(std.shading_mode)
		info["uv1_scale"] = [std.uv1_scale.x, std.uv1_scale.y, std.uv1_scale.z]
		info["uv1_offset"] = [std.uv1_offset.x, std.uv1_offset.y, std.uv1_offset.z]
		info["vertex_color_use_as_albedo"] = std.vertex_color_use_as_albedo
		info["normal_enabled"] = std.normal_enabled
		info["normal_texture"] = _register_texture(std.normal_texture, false, true, false, false, false, false)
		info["normal_scale"] = std.normal_scale
	elif mat is ShaderMaterial:
		var sm := mat as ShaderMaterial
		var sname := sm.shader.resource_path.get_file() if sm.shader != null else ""
		if (sname.is_empty() or sname.contains("::")) and sm.shader != null:
			var code := sm.shader.code
			if code.contains("tint_mask"):
				sname = "tinted.gdshader"
			elif code.contains("ground_map"):
				sname = "fuyuki_ground.gdshader"
		_shader_counts[sname] = _shader_counts.get(sname, 0) + 1
		info["type"] = "shader"
		info["shader"] = sname
		info["render_priority"] = sm.render_priority
		info["cull_disabled"] = sm.shader != null and sm.shader.code.contains("cull_disabled")
		var params := {}
		if sm.shader != null:
			for u in sm.shader.get_shader_uniform_list():
				var uname: String = u["name"]
				var val: Variant = sm.get_shader_parameter(uname)
				if val == null:
					continue
				if val is Texture2D:
					var is_srgb := _is_srgb_uniform(sname, uname)
					var is_nrm := _is_normal_uniform(sname, uname)
					var is_point := (uname == "ground_style")
					var is_clamp := (uname == "ground_map" or uname == "ground_style" or uname == "atlas")
					var is_uncomp := (uname == "ground_map" or uname == "ground_style")
					var flip_y := (uname == "ground_map" or uname == "ground_style")
					params[uname] = {"tex": _register_texture(val as Texture2D, is_srgb, is_nrm, is_point, is_clamp, is_uncomp, flip_y)}
				else:
					params[uname] = _to_json_val(val)
		info["params"] = params
	else:
		info["type"] = "unknown"

	_materials.append(info)
	return id


func _is_srgb_uniform(shader_name: String, uname: String) -> bool:
	if uname in ["albedo_texture", "color0", "color1", "color2", "color3"]:
		return true
	return false


func _is_normal_uniform(shader_name: String, uname: String) -> bool:
	return uname in ["wave_a", "wave_b", "ripples"]


func _register_texture(tex: Texture2D, is_srgb: bool, is_normal: bool, is_point: bool, is_clamp: bool, is_uncomp: bool, flip_y: bool) -> int:
	if tex == null:
		return -1
	var key := "%d_%d_%d" % [tex.get_rid().get_id(), 1 if flip_y else 0, 1 if is_point else 0]
	if _tex_ids.has(key):
		# Upgrade flags if needed
		var tid: int = _tex_ids[key]
		var m: Dictionary = _tex_meta[tid]
		m["is_srgb"] = m["is_srgb"] or is_srgb
		m["is_normal"] = m["is_normal"] or is_normal
		m["is_point"] = m["is_point"] or is_point
		m["is_clamp"] = m["is_clamp"] or is_clamp
		m["is_uncomp"] = m["is_uncomp"] or is_uncomp
		return tid

	var id := _textures.size()
	_tex_ids[key] = id
	var fname := "tex_%03d.png" % id
	var meta := {
		"id": id,
		"filename": fname,
		"name": tex.resource_name if not tex.resource_name.is_empty() else tex.resource_path.get_file(),
		"is_srgb": is_srgb,
		"is_normal": is_normal,
		"is_point": is_point,
		"is_clamp": is_clamp,
		"is_uncomp": is_uncomp,
		"flip_y": flip_y,
	}
	_textures.append(meta)
	_tex_meta[id] = {"tex": tex, "meta": meta, "is_srgb": is_srgb, "is_normal": is_normal, "is_point": is_point, "is_clamp": is_clamp, "is_uncomp": is_uncomp, "flip_y": flip_y}
	return id


func _save_all_textures() -> void:
	for id in _tex_meta:
		var entry: Dictionary = _tex_meta[id]
		var tex: Texture2D = entry["tex"]
		var meta: Dictionary = entry["meta"]
		meta["is_srgb"] = entry["is_srgb"]
		meta["is_normal"] = entry["is_normal"]
		meta["is_point"] = entry["is_point"]
		meta["is_clamp"] = entry["is_clamp"]
		meta["is_uncomp"] = entry["is_uncomp"]

		var img := tex.get_image()
		if img == null:
			push_warning("Texture %d (%s) has null image!" % [id, meta["name"]])
			continue
		if img.is_compressed():
			img = img.duplicate()
			img.decompress()
		else:
			img = img.duplicate()
		if entry["flip_y"]:
			img.flip_y()
		var out_path: String = _out_dir + "/textures/" + str(meta["filename"])
		var err: Error = img.save_png(out_path)
		if err != OK:
			push_warning("Failed saving PNG %s err=%d" % [out_path, err])


func _xf_to_unity_array(xf: Transform3D) -> Array:
	# Conjugate basis B by F = diag(1, 1, -1): B' = F * B * F
	# Row-major 3x3 + translation:
	# [b00, b01, -b02, b10, b11, -b12, -b20, -b21, b22, ox*S, oy*S, -oz*S]
	var b := xf.basis
	var o := xf.origin
	return [
		b.x.x, b.y.x, -b.z.x,
		b.x.y, b.y.y, -b.z.y,
		-b.x.z, -b.y.z, b.z.z,
		o.x * S, o.y * S, -o.z * S,
	]


func _to_json_val(v: Variant) -> Variant:
	if v == null:
		return null
	match typeof(v):
		TYPE_BOOL, TYPE_INT, TYPE_FLOAT, TYPE_STRING:
			return v
		TYPE_VECTOR2:
			var v2 := v as Vector2
			return [v2.x, v2.y]
		TYPE_VECTOR2I:
			var v2i := v as Vector2i
			return [v2i.x, v2i.y]
		TYPE_VECTOR3:
			var v3 := v as Vector3
			return [v3.x, v3.y, v3.z]
		TYPE_VECTOR4:
			var v4 := v as Vector4
			return [v4.x, v4.y, v4.z, v4.w]
		TYPE_VECTOR4I:
			var v4i := v as Vector4i
			return [v4i.x, v4i.y, v4i.z, v4i.w]
		TYPE_COLOR:
			var c := v as Color
			return [c.r, c.g, c.b, c.a]
		TYPE_ARRAY:
			var arr := []
			for item in (v as Array):
				arr.append(_to_json_val(item))
			return arr
		TYPE_DICTIONARY:
			var d := {}
			for k in (v as Dictionary):
				d[str(k)] = _to_json_val((v as Dictionary)[k])
			return d
		_:
			return str(v)


func _write_json(path: String, data: Variant) -> void:
	var f := FileAccess.open(path, FileAccess.WRITE)
	if f == null:
		push_error("Cannot open for write: " + path)
		return
	f.store_string(JSON.stringify(data, "\t"))
	f.close()
