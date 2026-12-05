// Retimed 8 players - per-player colour aura (thin glow on the body outline) and a coloured dot with the
// player number above each head. FFA: each player has their own colour. Teams: the aura uses the team colour,
// the dot also takes the team colour and the number tells teammates apart.
using System;
using System.Collections.Generic;
using Quantum;
using Quantum.Retimed.Assets;
using UnityEngine;

public static class RT8Overlay
{
	public static readonly Color[] PlayerColors =
	{
		new Color(1.00f, 0.25f, 0.25f),   // P1 red
		new Color(0.24f, 0.55f, 1.00f),   // P2 blue
		new Color(0.25f, 0.85f, 0.25f),   // P3 green
		new Color(1.00f, 0.85f, 0.00f),   // P4 yellow
		new Color(1.00f, 0.54f, 0.00f),   // P5 orange
		new Color(0.69f, 0.38f, 1.00f),   // P6 purple
		new Color(0.00f, 0.88f, 0.88f),   // P7 cyan
		new Color(1.00f, 0.38f, 0.75f),   // P8 pink
	};

	public static bool Enabled = Environment.GetEnvironmentVariable("RT8_NOAURA") != "1";

	public class Entry
	{
		public int Number;              // 1..8
		public Color Dot;
		public Color Aura;
		public CharacterReferences Character;
		public int SeenFrame;
		public bool Alive;
		public readonly List<Ring> Rings = new List<Ring>();
		public Renderer[] Sources;
		public MeshFilter[] SourceFilters;
	}

	public class Ring
	{
		public MeshRenderer Src;
		public MeshFilter SrcFilter;
		public MeshRenderer R;
		public MeshFilter F;
		public float Alpha;
		public Vector2 Dir;
		public float Dist;
		public Texture[] Tex = new Texture[0];
		public Color Col;
	}

	public static readonly Dictionary<int, Entry> Entries = new Dictionary<int, Entry>();
	public static Camera Cam;
	static bool _logged;
	static bool _hooked;
	static Shader _shader;
	static readonly Dictionary<long, Material> _mats = new Dictionary<long, Material>();

	public static Color ColorFor(int number) { return PlayerColors[Mathf.Clamp(number - 1, 0, 7)]; }

	// Called from QuantumWorld.OnUpdateView every rendered frame.
	public unsafe static void Track(Frame f, LocalComponents lc, int[] localPlayerIndices, Camera cam)
	{
		if (!Enabled || f == null || lc == null) return;
		try
		{
			Cam = cam;
			if (!_hooked) { Camera.onPreCull += OnPreCull; _hooked = true; }
			bool team = f.RuntimeConfig.RoundSettings.TeamMode == TeamMode.Team;
			int frame = Time.frameCount;
			PlayerIterator it = f.GetAllPlayers();
			while (it.Next())
			{
				Player* p = it.Current;
				int pr = p->Fields.PlayerRef;
				int number = -1;
				if (localPlayerIndices != null)
					for (int i = 0; i < localPlayerIndices.Length; i++) if (localPlayerIndices[i] == pr) { number = i + 1; break; }
				if (number < 1 || number > 8) continue;
				PlayerInstance inst = lc.GetPlayerInstance(p->EntityRef);
				if (inst == null || inst.Character == null) continue;
				int key = inst.Character.GetInstanceID();
				if (!Entries.TryGetValue(key, out Entry e))
				{
					e = new Entry { Character = inst.Character };
					Entries[key] = e;
					Build(e);
				}
				e.Number = number;
				e.Dot = ColorFor(number);
				Color aura = e.Dot;
				if (team)
				{
					int c = p->PlayerSkin.ColorID;
					if (c >= 0 && c < Game.Assets.ColorSkins.Length) aura = Game.Assets.ColorSkins[c].Color;
				}
				e.Dot = aura;   // teams: dot in the team colour too, the number stays the player's own
				if (aura != e.Aura) { e.Aura = aura; Recolor(e); }
				DeathState ds = p->PlayerDeath.State;
				e.Alive = ds == DeathState.Alive || ds == DeathState.Invincible;
				e.SeenFrame = frame;
			}
			// players that left / despawned: hide their rings
			List<int> dead = null;
			foreach (var kv in Entries)
			{
				if (kv.Value.Character == null) { (dead ?? (dead = new List<int>())).Add(kv.Key); continue; }
				if (frame - kv.Value.SeenFrame > 2) foreach (var r in kv.Value.Rings) if (r.R != null) r.R.enabled = false;
			}
			if (dead != null) foreach (int k in dead) Entries.Remove(k);
		}
		catch (Exception ex) { RT8Mod.Log("overlay error: " + ex); Enabled = false; }
	}

	static void Build(Entry e)
	{
		CharacterReferences c = e.Character;
		// Visible body meshes: the skeleton's own renderer, or the separated part renderers if the skeleton is split.
		var srcs = new List<MeshRenderer>();
		if (c.RenderParts != null) foreach (var r in c.RenderParts) if (r != null) srcs.Add(r);
		MeshRenderer main = c.SkeletonAnimation != null ? c.SkeletonAnimation.GetComponent<MeshRenderer>() : null;
		if (main != null && !srcs.Contains(main)) srcs.Add(main);
		if (!_logged)
		{
			_logged = true;
			RT8Mod.Log($"overlay: character {c.name} renderers={srcs.Count} shader(GUI/Text)={(Shader.Find("GUI/Text Shader") != null)}");
			foreach (var r in srcs)
				RT8Mod.Log($"  renderer {r.name} enabled={r.enabled} active={r.gameObject.activeInHierarchy} layer={r.sortingLayerName} order={r.sortingOrder} mats={r.sharedMaterials.Length} shader={(r.sharedMaterial != null ? r.sharedMaterial.shader.name : "-")} bounds={r.bounds.size}");
		}
		if (_shader == null) _shader = Shader.Find("GUI/Text Shader");
		if (_shader == null) return;
		// thin crisp outline + a softer, wider ring = subtle glow
		var dirs = new Vector2[8];
		for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; dirs[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }
		float[] dist = { 1f, 2.1f };
		float[] alpha = { 0.95f, 0.35f };
		foreach (var src in srcs)
		{
			MeshFilter sf = src.GetComponent<MeshFilter>();
			if (sf == null) continue;
			for (int k = 0; k < dist.Length; k++)
				for (int i = 0; i < 8; i++)
				{
					var go = new GameObject("RT8Aura");
					go.layer = src.gameObject.layer;
					go.transform.SetParent(src.transform, false);
					var ring = new Ring { Src = src, SrcFilter = sf, F = go.AddComponent<MeshFilter>(), R = go.AddComponent<MeshRenderer>(), Alpha = alpha[k], Dir = dirs[i], Dist = dist[k] };
					ring.R.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
					ring.R.receiveShadows = false;
					ring.R.sortingLayerID = src.sortingLayerID;
					e.Rings.Add(ring);
				}
		}
	}

	static void Recolor(Entry e)
	{
		foreach (var ring in e.Rings) ring.Tex = new Texture[0];   // forces SyncMaterials on the next draw
	}

	// Rebuilds a ring's materials when the part's textures or the colour change. Returns false while a
	// part has no texture yet (drawing it then would give a solid coloured quad).
	static bool SyncMaterials(Ring ring, Color c)
	{
		Material[] sm = ring.Src.sharedMaterials;
		bool same = sm.Length == ring.Tex.Length && ring.Col == c;
		for (int i = 0; same && i < sm.Length; i++) same = sm[i] != null && sm[i].mainTexture == ring.Tex[i];
		if (same) return ring.Tex.Length > 0;
		var tex = new Texture[sm.Length];
		var mats = new Material[sm.Length];
		for (int i = 0; i < sm.Length; i++)
		{
			tex[i] = sm[i] != null ? sm[i].mainTexture : null;
			if (tex[i] == null) { ring.Tex = new Texture[0]; return false; }
			mats[i] = MatFor(tex[i], c, ring.Alpha);
		}
		ring.Tex = tex; ring.Col = c;
		ring.R.sharedMaterials = mats;
		return sm.Length > 0;
	}

	static Material MatFor(Texture tex, Color c, float a)
	{
		long key = ((long)(tex != null ? tex.GetInstanceID() : 0) << 32) ^ ((long)Mathf.RoundToInt(c.r * 255) << 24) ^ (Mathf.RoundToInt(c.g * 255) << 16) ^ (Mathf.RoundToInt(c.b * 255) << 8) ^ Mathf.RoundToInt(a * 255);
		if (_mats.TryGetValue(key, out Material m) && m != null) return m;
		m = new Material(_shader) { name = "RT8Aura" };
		if (tex != null) m.mainTexture = tex;
		m.color = new Color(c.r, c.g, c.b, a);
		_mats[key] = m;
		return m;
	}

	// After every LateUpdate (Spine rebuilds its mesh there): copy the current mesh, visibility and sorting.
	static void OnPreCull(Camera cam)
	{
		if (!Enabled || cam != Cam) return;
		int frame = Time.frameCount;
		foreach (var e in Entries.Values)
		{
			if (e.Character == null) continue;
			bool seen = frame - e.SeenFrame <= 2;
			// outline sits just behind the lowest part of this character
			int minOrder = int.MaxValue;
			foreach (var ring in e.Rings) if (ring.Src != null && ring.Src.sortingOrder < minOrder) minOrder = ring.Src.sortingOrder;
			foreach (var ring in e.Rings)
			{
				if (ring.R == null || ring.Src == null) continue;
				bool vis = seen && e.Alive && ring.Src.enabled && ring.Src.gameObject.activeInHierarchy && ring.SrcFilter.sharedMesh != null;
				ring.R.enabled = vis;
				if (!vis) continue;
				if (!SyncMaterials(ring, e.Aura)) { ring.R.enabled = false; continue; }
				ring.F.sharedMesh = ring.SrcFilter.sharedMesh;
				ring.R.sortingLayerID = ring.Src.sortingLayerID;
				ring.R.sortingOrder = minOrder - 1;
				// offset in world units relative to the body height, converted to the part's local space
				float h = Mathf.Max(0.2f, ring.Src.bounds.size.y);
				Vector3 world = new Vector3(ring.Dir.x, ring.Dir.y, 0f) * (h * 0.016f * ring.Dist);
				Vector3 ls = ring.Src.transform.lossyScale;
				ring.R.transform.localPosition = new Vector3(world.x / NonZero(ls.x), world.y / NonZero(ls.y), 0.001f);
			}
		}
	}

	static float NonZero(float v) { return Mathf.Abs(v) < 1e-4f ? 1e-4f : v; }

	// Dot + number above each head (IMGUI, called from RT8Behaviour.OnGUI).
	static Texture2D _disc;
	static GUIStyle _num;
	public static void DrawHeads()
	{
		if (!Enabled || Cam == null || Event.current.type != EventType.Repaint) return;
		if (_disc == null) _disc = MakeDisc(64);
		if (_num == null) _num = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
		int frame = Time.frameCount;
		float size = Mathf.Max(13f, Screen.height / 46f);
		_num.fontSize = Mathf.RoundToInt(size * 0.66f);
		foreach (var e in Entries.Values)
		{
			if (e.Character == null || !e.Alive || frame - e.SeenFrame > 2) continue;
			Renderer body = null;
			Bounds b = default(Bounds);
			foreach (var ring in e.Rings)
				if (ring.Src != null && ring.Src.enabled && ring.Src.gameObject.activeInHierarchy)
				{
					if (body == null) { body = ring.Src; b = ring.Src.bounds; } else b.Encapsulate(ring.Src.bounds);
				}
			if (body == null) continue;
			Vector3 sp = Cam.WorldToScreenPoint(new Vector3(b.center.x, b.max.y, b.center.z));
			if (sp.z < 0f) continue;
			float x = sp.x, y = Screen.height - sp.y - size * 0.6f;
			var r = new Rect(x - size / 2f, y - size, size, size);
			GUI.color = new Color(0f, 0f, 0f, 0.6f);
			GUI.DrawTexture(new Rect(r.x - 1.5f, r.y - 1.5f, r.width + 3f, r.height + 3f), _disc);
			GUI.color = e.Dot;
			GUI.DrawTexture(r, _disc);
			GUI.color = Color.white;
			_num.normal.textColor = (e.Dot.r * 0.3f + e.Dot.g * 0.59f + e.Dot.b * 0.11f) > 0.6f ? Color.black : Color.white;
			GUI.Label(r, e.Number.ToString(), _num);
		}
		GUI.color = Color.white;
	}

	static Texture2D MakeDisc(int n)
	{
		var t = new Texture2D(n, n, TextureFormat.ARGB32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
		float c = (n - 1) / 2f;
		for (int y = 0; y < n; y++)
			for (int x = 0; x < n; x++)
			{
				float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
				t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(c - d + 0.5f)));
			}
		t.Apply();
		return t;
	}
}
