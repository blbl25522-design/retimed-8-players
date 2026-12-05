// Retimed 8 local players mod - runtime glue compiled into Assembly-CSharp.
using System;
using System.Collections.Generic;
using System.Reflection;
using Quantum;
using Quantum.Retimed.Assets;
using Quantum.Retimed.Util;
using Rewired;
using UnityEngine;
using UnityEngine.UI;

public static class RT8Mod
{
	public const int MaxLocalPlayers = 8;   // gamepads; Rewired id 4 stays the keyboard
	public const int RoomCount = 4;         // physical rooms in the character-select level

	public static readonly List<PlayerStartSetting> Guests = new List<PlayerStartSetting>();

	public static void Log(string s) { Debug.Log("[RT8] " + s); }

	// Extra ammunition crates (more than 4 players) have no object in the level scene: clone the first one
	// and put it where the simulation placed the crate (same offset as the original crate 0 has).
	public unsafe static AmmunitionReference AmmoReference(LevelReferences refs, Frame f, AmmunitionCrate* crate, int index)
	{
		AmmunitionReference[] arr = refs.AmmunitionReferences;
		if (index < arr.Length && arr[index] != null && !arr[index].name.EndsWith("_RT8")) return arr[index];
		AmmunitionReference src = arr[0];
		AmmunitionReference clone = (index < arr.Length) ? arr[index] : null;
		if (clone == null)
		{
			clone = UnityEngine.Object.Instantiate(src, src.transform.parent);
			clone.name = src.name + "_RT8";
			if (arr.Length <= index) { Array.Resize(ref arr, index + 1); refs.AmmunitionReferences = arr; }
			arr[index] = clone;
		}
		Vector3 offset = Vector3.zero;
		LevelData ld = f.Map.UserAsset.Instance as LevelData;
		if (ld != null && ld.AmmunitionCrates != null && ld.AmmunitionCrates.Length > 0)
		{
			var p0 = ld.AmmunitionCrates[0].Position;
			offset = src.transform.position - new Vector3(p0.X.AsFloat, p0.Y.AsFloat, src.transform.position.z);
		}
		var p = crate->Transform2D.Position;
		clone.transform.position = new Vector3(p.X.AsFloat, p.Y.AsFloat, src.transform.position.z) + offset;
		Log($"extra crate {index} at {clone.transform.position}");
		return clone;
	}

	// ------------------------------------------------------------------ Rewired: 8 pads + keyboard
	static bool _initDone;

	// Called from the top of Game.Awake (player builds ignore new RuntimeInitializeOnLoadMethod attributes).
	public static void Init()
	{
		if (_initDone) return;
		_initDone = true;
		Log("Retimed 8 Players mod v1.0");
		try
		{
			ExpandRewired("Game.Awake");
			if (ReInput.isReady) Log("Rewired players after expand: " + ReInput.players.playerCount);
		}
		catch (Exception e) { Debug.LogError("[RT8] Rewired expand failed: " + e); }
		try
		{
			var go = new GameObject("RT8Mod");
			UnityEngine.Object.DontDestroyOnLoad(go);
			go.AddComponent<RT8Behaviour>();
		}
		catch (Exception e) { Debug.LogError("[RT8] init failed: " + e); }
	}

	static void ExpandRewired(string when)
	{
		var managers = Resources.FindObjectsOfTypeAll<InputManager_Base>();
		Log(when + ": InputManagers found=" + managers.Length + " ReInput.isReady=" + ReInput.isReady);
		foreach (var im in managers)
		{
			Rewired.Data.UserData ud = im.userData;
			if (ud == null) continue;
			string[] names = ud.GetPlayerNames();
			int[] ids = ud.GetPlayerIds();
			Log("Rewired players: " + string.Join(", ", names) + " ids: " + string.Join(",", Array.ConvertAll(ids, i => i.ToString())));
			// Runtime player id = list index - 1 (index 0 is "System"). The game expects
			// pads at runtime 0-3 and the keyboard at runtime 4, so new pads must go after it.
			int kb = Array.FindIndex(names, n => n.IndexOf("Keyboard", StringComparison.OrdinalIgnoreCase) >= 0);
			if (kb < 0) kb = Math.Min(5, names.Length - 1);
			int template = kb - 1;                       // last gamepad player (Player3)
			int pads = names.Length - 2;                 // minus System and keyboard
			int guard = 0, added = 0;
			while (pads < MaxLocalPlayers && guard++ < 16)
			{
				ud.DuplicatePlayer(template);            // inserted right after the template (before the keyboard)
				pads++;
				added++;
			}
			// move the keyboard back up to list index 5 (runtime id 4)
			string kbName = names[kb];
			for (int step = 0; step < 32; step++)
			{
				string[] cur = ud.GetPlayerNames();
				int at = Array.IndexOf(cur, kbName);
				if (at <= 5) break;
				if (!ud.ReorderPlayer(at, false, true) || Array.IndexOf(ud.GetPlayerNames(), kbName) == at)
				{
					// other offset convention: try the opposite flag
					ud.ReorderPlayer(at, true, true);
					if (Array.IndexOf(ud.GetPlayerNames(), kbName) >= at) { Debug.LogWarning("[RT8] cannot reorder keyboard player"); break; }
				}
			}
			if (added > 0 && ReInput.isReady && im.isActiveAndEnabled)
			{
				// Rewired already initialised from the old config: re-initialise it with the new players.
				MethodInfo reset = typeof(InputManager_Base).GetMethod("ResetAll", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
				Log("Rewired was ready, ResetAll=" + (reset != null));
				reset?.Invoke(im, null);
			}
			Log("Rewired players now: " + string.Join(", ", ud.GetPlayerNames()) + " ids: " +
				string.Join(",", Array.ConvertAll(ud.GetPlayerIds(), i => i.ToString())));
		}
	}

	// ------------------------------------------------------------------ guests (players 5..8)
	public static bool IsGuestDevice(int deviceId)
	{
		for (int i = 0; i < Guests.Count; i++) if (Guests[i].DeviceIndex == deviceId) return true;
		return false;
	}

	static bool SkinUsed(int b, int s, CharacterSelection cs, PlayerStartSetting except)
	{
		for (int i = 0; i < Guests.Count; i++)
			if (Guests[i] != except && Guests[i].BaseSkinID == b && Guests[i].SubSkinID == s) return true;
		if (cs != null && cs.PlayerSelections != null)
			for (int i = 0; i < cs.PlayerSelections.Length; i++)
			{
				var p = cs.PlayerSelections[i];
				if (p != null && p.IsLocal && p.Setting != null && p.Setting.DeviceIndex != -1 && p.Setting.BaseSkinID == b && p.Setting.SubSkinID == s) return true;
			}
		return false;
	}

	// Picks the next skin after (b,s) that is selectable and not used by a room or another guest.
	static unsafe void NextSkin(Frame f, CharacterSelection cs, PlayerStartSetting g, int startIndex)
	{
		Quantum.CharacterSelection* sel = &f.Global->CharacterSelection;
		int sub = Math.Max(1, sel->SubSkinCount);
		int total = 4 * sub;
		// order: walk subskins from the top so guests rarely collide with room defaults
		for (int pass = 0; pass < 2; pass++)
			for (int k = 1; k <= total; k++)
			{
				int idx = (startIndex + k) % total;
				int b = idx % 4, s = (sub - 1) - (idx / 4);
				bool free = sel->FreeSkin[b * sub + s];
				if ((free || pass == 1) && !SkinUsed(b, s, cs, g))
				{
					g.BaseSkinID = b; g.SubSkinID = s; return;
				}
			}
	}

	static int SkinIndex(PlayerStartSetting g, int sub) { return ((sub - 1) - g.SubSkinID) * 4 + g.BaseSkinID; }

	// Arrows for guests: step = +-1 walks characters (left/right), +-4 walks one character's skins (up/down).
	public static unsafe void StepGuest(CharacterSelection cs, Frame f, int deviceId, TeamMode teamMode, int step)
	{
		PlayerStartSetting g = Guests.Find(x => x.DeviceIndex == deviceId);
		if (g == null) return;
		Quantum.CharacterSelection* sel = &f.Global->CharacterSelection;
		int sub = Math.Max(1, sel->SubSkinCount);
		int total = 4 * sub;
		int start = SkinIndex(g, sub);
		for (int pass = 0; pass < 2; pass++)
			for (int k = 1; k < total; k++)
			{
				int idx = ((start + step * k) % total + total) % total;
				if (idx == start) break;
				int b = idx % 4, s = (sub - 1) - (idx / 4);
				bool free = sel->FreeSkin[b * sub + s];
				if ((free || pass == 1) && !SkinUsed(b, s, cs, g))
				{
					g.BaseSkinID = b; g.SubSkinID = s;
					RefreshGuest(g, teamMode);
					Game.PlaySound(Game.Assets.AudioSettings.MenuPreclick);
					Log($"guest device {deviceId} step {step} -> skin {b}/{s}");
					return;
				}
			}
	}

	public static unsafe void AddOrCycleGuest(CharacterSelection cs, Frame f, int deviceId, TeamMode teamMode)
	{
		if (f.RuntimeConfig.RoundSettings.LevelMode == LevelMode.Online) return;
		PlayerStartSetting g = Guests.Find(x => x.DeviceIndex == deviceId);
		int sub = Math.Max(1, f.Global->CharacterSelection.SubSkinCount);
		if (g != null)
		{
			NextSkin(f, cs, g, SkinIndex(g, sub));
		}
		else
		{
			if (Guests.Count + RoomCount >= MaxLocalPlayers) return;
			g = new PlayerStartSetting { DeviceIndex = deviceId, ID = QuantumRoom.UserID, BaseSkinID = 0, SubSkinID = sub - 1 };
			// start on the character fewest players (rooms + guests) are using, so the 8 look different
			int[] use = new int[4];
			foreach (var o in Guests) use[o.BaseSkinID]++;
			if (cs != null && cs.PlayerSelections != null)
				foreach (var p in cs.PlayerSelections)
					if (p != null && p.IsLocal && p.Setting != null && p.Setting.DeviceIndex != -1 && p.Setting.BaseSkinID >= 0 && p.Setting.BaseSkinID < 4) use[p.Setting.BaseSkinID]++;
			int best = 0;
			for (int b = 1; b < 4; b++) if (use[b] < use[best]) best = b;
			NextSkin(f, cs, g, (best + 4 * sub - 1) % (4 * sub));   // NextSkin starts at startIndex+1 = (top subskin, best)
			Guests.Add(g);
		}
		RefreshGuest(g, teamMode);
		Log($"guest device {deviceId} -> skin {g.BaseSkinID}/{g.SubSkinID} team {g.TeamID} (guests={Guests.Count})");
	}

	static void RefreshGuest(PlayerStartSetting g, TeamMode teamMode)
	{
		int idx = Guests.IndexOf(g);
		if (teamMode == TeamMode.Team)
		{
			g.TeamID = idx % 2;
			g.ColorID = g.TeamID;
		}
		else
		{
			g.TeamID = RoomCount + idx;
			g.ColorID = Game.Assets.CharacterSkins[g.BaseSkinID].DefaultColorSkinID;
		}
		g.Name = Game.Assets.CharacterSkins[g.BaseSkinID].Name;
	}

	public static void RemoveGuest(int deviceId, TeamMode teamMode)
	{
		int n = Guests.RemoveAll(x => x.DeviceIndex == deviceId);
		if (n > 0)
		{
			for (int i = 0; i < Guests.Count; i++) RefreshGuest(Guests[i], teamMode);
			Log("guest device " + deviceId + " left");
		}
	}

	// Called when character select hands over to level selection.
	public static void AppendGuests(List<PlayerStartSetting> localPlayers, RoundSettings rs)
	{
		if (rs.LevelMode == LevelMode.Online || rs.StoryMode) { Guests.Clear(); return; }
		foreach (var g in Guests)
		{
			if (localPlayers.Count >= MaxLocalPlayers) break;
			localPlayers.Add(new PlayerStartSetting
			{
				BaseSkinID = g.BaseSkinID, SubSkinID = g.SubSkinID, ColorID = g.ColorID, TeamID = g.TeamID,
				Name = g.Name, DeviceIndex = g.DeviceIndex, ID = g.ID
			});
		}
		Log("match players: " + localPlayers.Count + " (guests " + Guests.Count + ")");
	}

	// ------------------------------------------------------------------ UI arrays -> 9 entries
	public static T[] Grow<T>(T[] arr, int n) where T : Component
	{
		if (arr == null || arr.Length == 0 || arr.Length >= n) return arr;
		var list = new List<T>(arr);
		T last = arr[arr.Length - 1];
		RectTransform lastRt = last.transform as RectTransform;
		RectTransform prevRt = arr.Length > 1 ? arr[arr.Length - 2].transform as RectTransform : null;
		Vector2 step = (lastRt != null && prevRt != null) ? lastRt.anchoredPosition - prevRt.anchoredPosition : Vector2.zero;
		bool inLayout = last.transform.parent != null && last.transform.parent.GetComponent<LayoutGroup>() != null;
		while (list.Count < n)
		{
			T c = UnityEngine.Object.Instantiate(last.gameObject, last.transform.parent, false).GetComponent<T>();
			c.gameObject.name = last.gameObject.name + "_rt8_" + list.Count;
			if (!inLayout && lastRt != null)
			{
				((RectTransform)c.transform).anchoredPosition = lastRt.anchoredPosition + step * (list.Count - arr.Length + 1);
			}
			list.Add(c);
		}
		return list.ToArray();
	}

	public static void ExpandIngameUI(IngameUI ui)
	{
		try
		{
			int n = MaxLocalPlayers + 1;
			int before = ui.ScoreReferences.Length;
			ScoreReference[] originals = (ScoreReference[])ui.ScoreReferences.Clone();
			ui.ScoreReferences = Grow(ui.ScoreReferences, n);
			int players = Game.Current != null ? Game.Current.LocalPlayers.Count : 0;
			if (players > before && Game.Current.PlayRoundSettings.TeamMode == TeamMode.FreeForAll)
				LayoutScores(ui, originals, players);
			foreach (var s in ui.ScoreReferences) s.Heads = Grow(s.Heads, n);
			int endBefore = ui.EndScores.Length;
			ui.EndScores = Grow(ui.EndScores, n);
			FitEndScores(ui, endBefore);
			ui.RoundEndScores = Grow(ui.RoundEndScores, n);
			Log($"IngameUI expanded: scores {before}->{ui.ScoreReferences.Length}, end {endBefore}->{ui.EndScores.Length}, roundEnd {ui.RoundEndScores.Length}");
		}
		catch (Exception e) { Debug.LogError("[RT8] ExpandIngameUI: " + e); }
	}

	// The HUD has 4 score panels (2 left, 2 right of the kill-cap crown). For 5-8 players put
	// up to 4 smaller panels on each side, keeping the claim order left -> right.
	static void LayoutScores(IngameUI ui, ScoreReference[] originals, int players)
	{
		if (originals.Length < 4) return;
		var sorted = new List<ScoreReference>(originals);
		sorted.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
		Vector3 l0 = sorted[0].transform.position, l1 = sorted[1].transform.position;
		Vector3 r0 = sorted[2].transform.position, r1 = sorted[3].transform.position;
		float w = l1.x - l0.x;                       // distance between two neighbouring panels
		int perSide = (players + 1) / 2;
		int leftCount = perSide, rightCount = players - perSide;
		float scale = Mathf.Clamp(2f / perSide * 1.15f, 0.55f, 1f);
		Vector3[] slots = new Vector3[players];
		// left side spreads outwards from the inner panel towards the screen edge
		float leftInner = l1.x + w * 0.15f, leftOuter = l0.x - w * 0.42f;
		float rightInner = r0.x - w * 0.15f, rightOuter = r1.x + w * 0.42f;
		for (int i = 0; i < leftCount; i++)
		{
			float t = leftCount == 1 ? 0f : (float)i / (leftCount - 1);
			slots[i] = new Vector3(Mathf.Lerp(leftOuter, leftInner, t), l0.y, l0.z);
		}
		for (int i = 0; i < rightCount; i++)
		{
			float t = rightCount == 1 ? 0f : (float)i / (rightCount - 1);
			slots[leftCount + i] = new Vector3(Mathf.Lerp(rightInner, rightOuter, t), r0.y, r0.z);
		}
		var refs = new List<ScoreReference>(ui.ScoreReferences);
		for (int i = 0; i < players && i < refs.Count; i++)
		{
			refs[i].transform.position = slots[i];
			refs[i].transform.localScale = Vector3.one * scale;
		}
		Log($"score panels laid out for {players} players, scale {scale:0.00}");
	}

	// End-screen rows are stacked vertically; squeeze the 8 rows into the space of the original ones.
	static void FitEndScores(IngameUI ui, int originalCount)
	{
		if (originalCount < 2 || ui.EndScores.Length <= originalCount) return;
		var r0 = (RectTransform)ui.EndScores[0].transform;
		var parent = r0.parent as RectTransform;
		bool layout = parent != null && parent.GetComponent<LayoutGroup>() != null;
		bool rootIsCanvas = parent != null && parent.GetComponent<Canvas>() != null;
		Log($"end rows: parent={(parent ? parent.name : "-")} layout={layout} canvas={rootIsCanvas} rowH={r0.rect.height:0} y0={r0.anchoredPosition.y:0} y1={((RectTransform)ui.EndScores[1].transform).anchoredPosition.y:0}");
		int players = Game.Current != null ? Game.Current.LocalPlayers.Count : 0;
		if (players <= originalCount) return;
		float s = Mathf.Min(1f, 5.3f / players);
		// The rows live in a vertical layout group sized for 4 rows. Take over: switch the layout
		// off and place every row ourselves (Level only animates the x position of each row).
		float y0 = r0.anchoredPosition.y;
		float dy = ((RectTransform)ui.EndScores[1].transform).anchoredPosition.y - y0;
		if (layout) parent.GetComponent<LayoutGroup>().enabled = false;
		var fitter = parent != null ? parent.GetComponent<ContentSizeFitter>() : null;
		if (fitter != null) fitter.enabled = false;
		for (int i = 0; i < ui.EndScores.Length; i++)
		{
			var rt = (RectTransform)ui.EndScores[i].transform;
			rt.anchorMin = r0.anchorMin; rt.anchorMax = r0.anchorMax; rt.pivot = r0.pivot;
			rt.sizeDelta = r0.sizeDelta;
			rt.anchoredPosition = new Vector2(r0.anchoredPosition.x, y0 * s + dy * s * i);
			rt.localScale = new Vector3(s, s, 1f);
		}
		Log("end rows placed manually, scale " + s.ToString("0.00"));
		EndRowsUI = ui;
		EndRowsCount = players;
		_endRowsLogged = false;
	}

	public static IngameUI EndRowsUI;
	public static int EndRowsCount;
	static bool _endRowsLogged;

	// Runs every frame while the end screen shows: spread the rows over the container height
	// (the original layout spaces 4 rows over it) and keep them there whatever re-lays them out.
	public static void EnforceEndRows()
	{
		IngameUI ui = EndRowsUI;
		if (ui == null || ui.EndScores == null || ui.EndScores.Length == 0) return;
		var r0 = ui.EndScores[0].transform as RectTransform;
		if (r0 == null || !r0.gameObject.activeInHierarchy) return;
		var parent = r0.parent as RectTransform;
		if (parent == null) return;
		int n = Math.Max(4, Math.Min(EndRowsCount, ui.EndScores.Length));
		float rowH = r0.rect.height;
		var vlg = parent.GetComponent<VerticalLayoutGroup>();
		float gap = vlg != null ? vlg.spacing : 20f;
		float padTop = vlg != null ? vlg.padding.top : 0f;
		// A row's rect is much taller than its visible white bar (~62%), so rows can sit closer
		// than their rects. Measured in game: 8 rows fit above the buttons at scale 0.6.
		float s = n <= 4 ? 1f : Mathf.Clamp(0.6f + (8 - n) * 0.1f, 0.6f, 1f);
		float spacing = n <= 4 ? rowH + gap : rowH * s * 0.68f;
		float raise = n <= 4 ? 0f : rowH * 0.4f;       // start a little higher than the 4-row layout
		float h = parent.rect.height;
		if (!_endRowsLogged)
		{
			_endRowsLogged = true;
			var lgs = parent.GetComponents<Component>();
			Log($"end rows enforce: parentH={h:0} gap={gap:0} padTop={padTop:0} rowH={rowH:0} spacing={spacing:0} scale={s:0.00} row0 local=({r0.localPosition.x:0},{r0.localPosition.y:0}) s={r0.localScale.x:0.00} comps={string.Join(",", Array.ConvertAll(lgs, c => c.GetType().Name + (c is Behaviour b ? (b.enabled ? "+" : "-") : "")))}");
		}
		for (int i = 0; i < ui.EndScores.Length; i++)
		{
			var rt = (RectTransform)ui.EndScores[i].transform;
			float cy = parent.rect.yMax - padTop - rowH * s * 0.5f + raise - spacing * i;
			// pivot -> rect centre offset (rows may not use a centred pivot)
			float pivotOffset = (rt.pivot.y - 0.5f) * rowH * s;
			Vector3 lp = rt.localPosition;
			rt.localPosition = new Vector3(lp.x, cy + pivotOffset, lp.z);
			rt.localScale = new Vector3(s, s, 1f);
		}
	}
}

public class RT8Behaviour : MonoBehaviour
{
	int _autotest;
	float _readySince = -1f;
	bool _started;
	float _nextStat;
	int _matches;
	GUIStyle _style;

	void Awake()
	{
		int.TryParse(Environment.GetEnvironmentVariable("RT8_AUTOTEST") ?? "0", out _autotest);
		if (_autotest > 0) Debug.Log("[RT8] AUTOTEST players=" + _autotest);
	}

	bool _inputLogged;

	void Update()
	{
		Game g = Game.Current;
		if (g == null) return;
		if (!_inputLogged && ReInput.isReady && Time.unscaledTime > 5f)
		{
			_inputLogged = true;
			try
			{
				var sb = new System.Text.StringBuilder();
				foreach (Rewired.Player p in InputHandler.RewiredPlayers)
					sb.Append($" [{p.id}:{p.name} playing={p.isPlaying} pads={p.controllers.joystickCount} kb={p.controllers.hasKeyboard}]");
				Debug.Log($"[RT8] input: game sees {InputHandler.RewiredPlayers.Count} Rewired players, joysticks connected={ReInput.controllers.joystickCount}{sb}");
			}
			catch (Exception e) { Debug.LogError("[RT8] input log: " + e); }
		}
		if (_autotest > 0) AutoTest(g);
	}

	void LateUpdate()
	{
		try { RT8Mod.EnforceEndRows(); }
		catch (Exception e) { Debug.LogError("[RT8] EnforceEndRows: " + e); RT8Mod.EndRowsUI = null; }
	}

	unsafe void AutoTest(Game g)
	{
		if (!_started)
		{
			// the test script presses Enter on the title screen like a player would
			if (g.State == EGameState.MainMenu)
			{
				if (_readySince < 0) _readySince = Time.unscaledTime;
				if (Time.unscaledTime - _readySince > 3f)
				{
					if (Environment.GetEnvironmentVariable("RT8_CHARSELECT") == "1") StartAutoCharSelect(g);
					else StartAutoMatch(g);
				}
			}
			return;
		}
		if (_charSelectPhase > 0) { AutoCharSelect(g); return; }
		if (Time.unscaledTime > _nextStat)
		{
			_nextStat = Time.unscaledTime + 5f;
			Frame f = g.ActiveWorld?.QuantumGame?.Frames?.Verified;
			if (f == null) { Debug.Log("[RT8] stat: state=" + g.State + " (no frame)"); return; }
			int players = 0, alive = 0;
			var sb = new System.Text.StringBuilder();
			PlayerIterator it = f.GetAllPlayers();
			while (it.Next())
			{
				Quantum.Player* p = it.Current;
				players++;
				if (p->PlayerDeath.State == Quantum.DeathState.Alive || p->PlayerDeath.State == Quantum.DeathState.Invincible) alive++;
				sb.Append($" [{p->EntityIndex}:t{p->TeamID.ID} k{p->Score.KillCount} {p->PlayerDeath.State}]");
			}
			Debug.Log($"[RT8] stat: state={g.State} frame={f.Number} round={f.Global->Round.State} players={players} alive={alive} sessionPlayers={f.PlayerCount}{sb}");
		}
	}

	int _charSelectPhase;
	float _phaseTime;

	void StartAutoCharSelect(Game g)
	{
		_started = true;
		_charSelectPhase = 1;
		_phaseTime = Time.unscaledTime;
		RoundSettings rs = g.PlayRoundSettings;
		rs.LevelMode = LevelMode.Local;
		rs.TeamMode = (Environment.GetEnvironmentVariable("RT8_TEAM") == "1") ? TeamMode.Team : TeamMode.FreeForAll;
		Debug.Log("[RT8] AUTOTEST entering character select, mode=" + rs.TeamMode);
		Game.ChangeMainGameState(EGameState.CharacterSelection);
	}

	unsafe void AutoCharSelect(Game g)
	{
		float t = Time.unscaledTime - _phaseTime;
		Frame f = g.ActiveWorld?.QuantumGame?.Frames?.Predicted;
		var cs = g.References.CharacterSelection;
		if (_charSelectPhase == 1 && t > 12f && f != null && g.State == EGameState.CharacterSelection && cs != null)
		{
			// same calls the join code makes when a controller presses A with all 4 rooms taken
			for (int dev = 5; dev <= 8; dev++) RT8Mod.AddOrCycleGuest(cs, f, dev, g.PlayRoundSettings.TeamMode);
			RT8Mod.AddOrCycleGuest(cs, f, 6, g.PlayRoundSettings.TeamMode);   // cycle P6's skin
			RT8Mod.StepGuest(cs, f, 5, g.PlayRoundSettings.TeamMode, 1);    // arrows: right
			RT8Mod.StepGuest(cs, f, 5, g.PlayRoundSettings.TeamMode, -1);   // left
			RT8Mod.StepGuest(cs, f, 7, g.PlayRoundSettings.TeamMode, 4);    // down/up: subskin
			RT8Mod.StepGuest(cs, f, 7, g.PlayRoundSettings.TeamMode, -4);
			RT8Mod.StepGuest(cs, f, 7, g.PlayRoundSettings.TeamMode, 4);
			RT8Mod.AddOrCycleGuest(cs, f, 9, g.PlayRoundSettings.TeamMode);   // a 5th guest must be refused
			RT8Mod.RemoveGuest(8, g.PlayRoundSettings.TeamMode);
			RT8Mod.AddOrCycleGuest(cs, f, 8, g.PlayRoundSettings.TeamMode);   // leave + rejoin
			Debug.Log("[RT8] AUTOTEST guests=" + RT8Mod.Guests.Count + " (expect 4)");
			_charSelectPhase = 2; _phaseTime = Time.unscaledTime;
		}
		else if (_charSelectPhase == 2 && t > 15f)
		{
			// emulate the 4 room players, then the hand-over the mod patches into OnGameStateChange
			RoundSettings rs = g.PlayRoundSettings;
			var list = new List<PlayerStartSetting>();
			for (int i = 0; i < 4; i++)
				list.Add(new PlayerStartSetting { BaseSkinID = i, SubSkinID = 0, ColorID = rs.TeamMode == TeamMode.Team ? i % 2 : Game.Assets.CharacterSkins[i].DefaultColorSkinID,
					TeamID = rs.TeamMode == TeamMode.Team ? i % 2 : i, Name = Game.Assets.CharacterSkins[i].Name, DeviceIndex = i, ID = QuantumRoom.UserID });
			RT8Mod.AppendGuests(list, rs);
			foreach (var p in list) Debug.Log($"[RT8] AUTOTEST player dev{p.DeviceIndex} skin {p.BaseSkinID}/{p.SubSkinID} team {p.TeamID} color {p.ColorID} {p.Name}");
			_charSelectPhase = 0;
			_autotest = list.Count;
			_handOver = list;
			StartAutoMatch(g);
		}
	}

	List<PlayerStartSetting> _handOver;

	void StartAutoMatch(Game g)
	{
		_started = true;
		RoundSettings rs = g.PlayRoundSettings;
		rs.RandomInput = true;
		rs.LevelMode = LevelMode.Local;
		rs.TeamMode = (Environment.GetEnvironmentVariable("RT8_TEAM") == "1") ? TeamMode.Team : TeamMode.FreeForAll;
		rs.CharacterSelection = false;
		rs.StationaryCam = false;
		rs.AutoRestart = Environment.GetEnvironmentVariable("RT8_NORESTART") != "1";
		rs.AutoSkippLoadingScreen = true;
		int level = 1;
		int.TryParse(Environment.GetEnvironmentVariable("RT8_LEVEL") ?? "1", out level);
		rs.LevelIndex = level;
		rs.NumberOfRoundsPlayed = 0;
		rs.RoundScores.Clear();
		rs.PlayedLevels.Clear();
		rs.BannedAndSelectedLevels.Clear();
		g.CurrentModifier = UserSettings.Modifier;
		g.LocalPlayers.Clear();
		if (_handOver != null) g.LocalPlayers.AddRange(_handOver);
		for (int i = g.LocalPlayers.Count; i < _autotest; i++)
		{
			int b = i % 4, s = (i / 4) == 0 ? 0 : 3;
			bool team = rs.TeamMode == TeamMode.Team;
			g.LocalPlayers.Add(new PlayerStartSetting
			{
				BaseSkinID = b, SubSkinID = s,
				ColorID = team ? (i % 2) : Game.Assets.CharacterSkins[b].DefaultColorSkinID,
				TeamID = team ? (i % 2) : i,
				Name = Game.Assets.CharacterSkins[b].Name,
				DeviceIndex = i < 4 ? i : i + 1,
				ID = QuantumRoom.UserID
			});
		}
		Debug.Log($"[RT8] AUTOTEST starting match: players={g.LocalPlayers.Count} level={rs.LevelIndex} mode={rs.TeamMode} round={rs.RoundMode}");
		Game.ChangeMainGameState(EGameState.Play);
	}

	// Draws a (possibly atlas-packed) sprite into r, keeping its aspect ratio.
	static void DrawSprite(Rect r, Sprite sp)
	{
		if (sp == null || sp.texture == null) return;
		try
		{
			Rect tr = sp.textureRect;
			Texture t = sp.texture;
			float a = tr.width / Mathf.Max(1f, tr.height);
			Rect d = a >= 1f ? new Rect(r.x, r.y + (r.height - r.height / a) * 0.5f, r.width, r.height / a)
			                 : new Rect(r.x + (r.width - r.width * a) * 0.5f, r.y, r.width * a, r.height);
			GUI.DrawTextureWithTexCoords(d, t, new Rect(tr.x / t.width, tr.y / t.height, tr.width / t.width, tr.height / t.height));
		}
		catch (Exception e) { if (!_spriteErr) { _spriteErr = true; Debug.LogWarning("[RT8] head icon: " + e.Message); } }
	}
	static bool _spriteErr;

	void OnGUI()
	{
		Game g = Game.Current;
		if (g == null) return;
		if (g.State == EGameState.Play || g.State == EGameState.CharacterSelection) RT8Overlay.DrawHeads();
		if (g.State != EGameState.CharacterSelection) return;
		if (_style == null)
		{
			_style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(14, Screen.height / 40), fontStyle = FontStyle.Bold };
			_style.normal.textColor = Color.white;
			_small = new GUIStyle(_style) { fontSize = Mathf.Max(11, Screen.height / 56), fontStyle = FontStyle.Normal };
			_numStyle = new GUIStyle(_style) { alignment = TextAnchor.MiddleCenter };
		}
		float h = _style.fontSize * 1.6f;
		float w = _style.fontSize * 20f;
		float rowH = h * 1.5f;
		float total = h + rowH * 4 + _small.fontSize * 1.8f;
		// bottom-right: open sky in the character-select level, so the 4 rooms stay visible
		float x = Screen.width - w - 18f, y = Screen.height - total - 18f;
		GUI.color = new Color(0f, 0f, 0f, 0.55f);
		GUI.DrawTexture(new Rect(x - 8, y - 4, w + 16, total + 8), Texture2D.whiteTexture);
		GUI.color = Color.white;
		GUI.Label(new Rect(x, y, w, h), "Extra players (P5-P8)", _style);
		y += h;
		bool team = g.PlayRoundSettings.TeamMode == TeamMode.Team;
		for (int i = 0; i < 4; i++)
		{
			int num = RT8Mod.RoomCount + 1 + i;
			float icon = rowH - 6f;
			// player number disc in the player's colour (same as the dot above the head in game)
			Color pc = RT8Overlay.ColorFor(num);
			var disc = new Rect(x, y + 3f, icon, icon);
			GUI.color = pc;
			GUI.DrawTexture(disc, Disc());
			GUI.color = Color.white;
			_numStyle.normal.textColor = (pc.r * 0.3f + pc.g * 0.59f + pc.b * 0.11f) > 0.6f ? Color.black : Color.white;
			GUI.Label(disc, num.ToString(), _numStyle);
			float tx = x + icon + 10f;
			if (i < RT8Mod.Guests.Count)
			{
				var gs = RT8Mod.Guests[i];
				var skin = Game.Assets.CharacterSkins[gs.BaseSkinID];
				Sprite head = null;
				if (skin.Subskins != null && gs.SubSkinID >= 0 && gs.SubSkinID < skin.Subskins.Length) head = skin.Subskins[gs.SubSkinID].HeadAlive;
				DrawSprite(new Rect(tx, y + 3f, icon, icon), head);
				GUI.color = pc;
				GUI.Label(new Rect(tx + icon + 8f, y + (rowH - h) * 0.5f, w - (tx - x) - icon - 8f, h), skin.Name + (team ? $"  (team {gs.TeamID + 1})" : ""), _style);
			}
			else
			{
				GUI.color = new Color(1f, 1f, 1f, 0.55f);
				GUI.Label(new Rect(tx, y + (rowH - h) * 0.5f, w - (tx - x), h), "Press A / ✕ to join", _style);
			}
			GUI.color = Color.white;
			y += rowH;
		}
		GUI.color = new Color(1f, 1f, 1f, 0.8f);
		GUI.Label(new Rect(x, y, w, _small.fontSize * 1.8f), "Arrows: change character / skin     B / ◯: leave", _small);
		GUI.color = Color.white;
	}

	GUIStyle _small, _numStyle;
	static Texture2D _disc;
	static Texture2D Disc()
	{
		if (_disc != null) return _disc;
		int n = 64; float c = (n - 1) / 2f;
		_disc = new Texture2D(n, n, TextureFormat.ARGB32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
		for (int yy = 0; yy < n; yy++)
			for (int xx = 0; xx < n; xx++)
			{
				float d = Mathf.Sqrt((xx - c) * (xx - c) + (yy - c) * (yy - c));
				_disc.SetPixel(xx, yy, new Color(1f, 1f, 1f, Mathf.Clamp01(c - d + 0.5f)));
			}
		_disc.Apply();
		return _disc;
	}
}
