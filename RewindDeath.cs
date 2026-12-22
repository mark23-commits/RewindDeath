using System;
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RewindDeath
{
    // Takes a snapshot every 60 seconds. A hit that would kill you rewinds to it instead.
    public class RewindScript : ThunderScript
    {
        const float SnapshotEvery = 60f;   // seconds between snapshots
        const float LethalShare = 0.05f;   // at or below 5% health also counts as death
        const float ProtectSeconds = 4f;   // invincibility after a rewind

        class NpcSave
        {
            public string id; public Vector3 pos; public float rotY, health; public int faction;
        }

        class ItemSave
        {
            public Item original; public string id; public Vector3 pos, vel, spin; public Quaternion rot;
            public bool held; public Side side;
        }

        class Snapshot
        {
            public float health; public Vector3 pos; public Quaternion rot;
            public List<NpcSave> npcs = new List<NpcSave>();
            public List<ItemSave> items = new List<ItemSave>();
            public HashSet<Item> stowed = new HashSet<Item>();   // holstered or racked: never despawned
        }

        Snapshot snap;
        Creature player;
        Level level;
        float nextSnapshot, restoreAt, protectUntil;
        int step;                        // 0 = normal, 1 = clear loose items, 2 = respawn
        bool wasInvincible, protecting;
        int generation;                  // stops late spawns from an older rewind

        public override void ScriptUpdate()
        {
            Creature current = Player.local != null ? Player.local.creature : null;
            if (current != player || Level.current != level) Attach(current);
            if (player == null || !player.loaded) return;

            if (protecting && step == 0 && Time.unscaledTime >= protectUntil)
            {
                protecting = false;
                GameManager.SetPlayerInvincibility(wasInvincible);
            }

            if (step != 0)
            {
                if (Time.unscaledTime >= restoreAt) ContinueRewind();
                return;
            }

            // Catches damage that does not come from a hit, such as fire
            if (snap != null && !protecting && !Player.invincibility && player.currentHealth <= player.maxHealth * LethalShare)
            {
                StartRewind();
                return;
            }

            if (Time.time >= nextSnapshot) TakeSnapshot();
        }

        void Attach(Creature current)
        {
            if (player != null) player.OnDamageEvent -= OnPlayerDamaged;
            if (protecting) GameManager.SetPlayerInvincibility(wasInvincible);
            player = current;
            level = Level.current;
            snap = null;
            step = 0;
            protecting = false;
            generation++;
            nextSnapshot = Time.time + 5f;   // first snapshot shortly after the level loads
            if (player != null) player.OnDamageEvent += OnPlayerDamaged;
        }

        void OnPlayerDamaged(CollisionInstance hit, EventTime time)
        {
            if (time != EventTime.OnStart || hit == null || snap == null) return;
            if (step != 0 || protecting)
            {
                hit.damageStruct.damage = 0f;
                return;
            }
            if (player.currentHealth - hit.damageStruct.damage > player.maxHealth * LethalShare) return;

            hit.damageStruct.damage = 0f;
            StartRewind();
        }

        void TakeSnapshot()
        {
            // Never save a moment where you are nearly dead, or you would rewind into a death loop
            if (player.currentHealth < player.maxHealth * 0.25f)
            {
                nextSnapshot = Time.time + 5f;
                return;
            }

            var s = new Snapshot
            {
                health = player.currentHealth,
                pos = Player.local.transform.position,
                rot = Player.local.transform.rotation
            };

            foreach (Creature c in Creature.allActive)
            {
                if (c == null || c.isPlayer || c.isKilled || c.data == null) continue;
                s.npcs.Add(new NpcSave
                {
                    id = c.data.id, pos = c.transform.position, rotY = c.transform.eulerAngles.y,
                    health = c.currentHealth, faction = c.factionId
                });
            }

            foreach (Item item in Item.allActive)
            {
                if (item == null || item.data == null || item.isBrokenPiece) continue;
                if (item.holder != null) { s.stowed.Add(item); continue; }
                RagdollHand hand = item.mainHandler;
                bool held = hand != null && hand.creature == player;
                if (hand != null && !held) continue;   // NPC weapons come back with the NPC
                s.items.Add(new ItemSave
                {
                    original = item, id = item.data.id,
                    pos = item.transform.position, rot = item.transform.rotation,
                    vel = item.physicBody != null ? item.physicBody.velocity : Vector3.zero,
                    spin = item.physicBody != null ? item.physicBody.angularVelocity : Vector3.zero,
                    held = held, side = held ? hand.side : Side.Right
                });
            }

            snap = s;
            nextSnapshot = Time.time + SnapshotEvery;
            Buzz(0.3f);
            Debug.Log("[Rewind] Snapshot: " + s.npcs.Count + " NPCs, " + s.items.Count + " items");
        }

        void StartRewind()
        {
            Debug.Log("[Rewind] Rewinding");
            if (!protecting) wasInvincible = Player.invincibility;
            protecting = true;
            GameManager.SetPlayerInvincibility(true);
            generation++;
            player.currentHealth = snap.health;
            Buzz(1f);

            if (player.handLeft != null) player.handLeft.UnGrab(false);
            if (player.handRight != null) player.handRight.UnGrab(false);

            foreach (Creature c in new List<Creature>(Creature.allActive))
                if (c != null && !c.isPlayer) Try(() => c.Despawn());

            step = 1;
            restoreAt = Time.unscaledTime + 0.3f;
        }

        void ContinueRewind()
        {
            if (step == 1)
            {
                // Done after the NPCs are gone, so the weapons they dropped are cleared too
                foreach (Item item in new List<Item>(Item.allActive))
                {
                    if (item == null || item.data == null || item.holder != null || snap.stowed.Contains(item)) continue;
                    if (item.mainHandler != null) continue;
                    Try(() => item.Despawn());
                }
                step = 2;
                restoreAt = Time.unscaledTime + 0.3f;
                return;
            }

            Player.local.Teleport(snap.pos, snap.rot, false, false);
            player.currentHealth = snap.health;
            int mine = generation;

            foreach (NpcSave saved in snap.npcs) Try(() => SpawnNpc(saved, mine));
            foreach (ItemSave saved in snap.items) Try(() => SpawnItem(saved, mine));

            step = 0;
            protectUntil = Time.unscaledTime + ProtectSeconds;
            nextSnapshot = Time.time + SnapshotEvery;
        }

        void SpawnNpc(NpcSave saved, int mine)
        {
            CreatureData data = Catalog.GetData<CreatureData>(saved.id);
            if (data == null) return;
            data.SpawnAsync(saved.pos, saved.rotY, null, true, null, c =>
            {
                if (mine != generation) { c.Despawn(); return; }
                c.SetFaction(saved.faction);
                c.currentHealth = saved.health;
            });
        }

        void SpawnItem(ItemSave saved, int mine)
        {
            // If you have since holstered this exact item, keep it instead of making a copy
            if (saved.original != null && saved.original.holder != null) return;
            ItemData data = Catalog.GetData<ItemData>(saved.id);
            if (data == null) return;
            data.SpawnAsync(item =>
            {
                if (mine != generation) { item.Despawn(); return; }
                if (saved.held)
                {
                    RagdollHand hand = saved.side == Side.Left ? player.handLeft : player.handRight;
                    Handle handle = item.GetMainHandle(saved.side);
                    if (hand != null && handle != null) hand.Grab(handle, true);
                }
                else if (item.physicBody != null)
                {
                    item.physicBody.velocity = saved.vel;
                    item.physicBody.angularVelocity = saved.spin;
                }
            }, saved.pos, saved.rot);
        }

        static void Buzz(float strength)
        {
            Try(() =>
            {
                PlayerControl.GetHand(Side.Left)?.HapticShort(strength);
                PlayerControl.GetHand(Side.Right)?.HapticShort(strength);
            });
        }

        // One broken object must not stop the rest of the rewind
        static void Try(Action action)
        {
            try { action(); }
            catch (Exception e) { Debug.LogWarning("[Rewind] " + e.Message); }
        }
    }
}
