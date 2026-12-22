// Compile-only declarations of the few game functions RewindDeath uses. No game code in here.
// The real ThunderRoad.dll on the headset supplies them. Never put this file's DLL in the mod folder.
#pragma warning disable 0067, 0649
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ThunderRoad
{
    public enum Side { Right = 0, Left = 1 }
    public enum EventTime { OnStart = 0, OnEnd = 1 }

    public class ThunderBehaviour : MonoBehaviour { }
    public abstract class ThunderEntity : ThunderBehaviour { }
    public class CatalogData { public string id; }
    public class EntityData : CatalogData { }
    public class WayPoint : MonoBehaviour { }
    public abstract class ContentCustomData { }

    public static class Catalog
    {
        public static T GetData<T>(string id, bool logWarning = true) where T : CatalogData => default;
    }

    public class CreatureData : EntityData
    {
        public void SpawnAsync(Vector3 position, float rotationY, Transform parent = null, bool pooled = true,
            WayPoint[] waypoints = null, Action<Creature> callback = null) { }
    }

    public class ItemData : EntityData
    {
        public void SpawnAsync(Action<Item> callback, Vector3? position = null, Quaternion? rotation = null, Transform parent = null,
            bool pooled = true, List<ContentCustomData> customDataList = null, Item.Owner owner = Item.Owner.None) { }
    }

    public struct DamageStruct { public float damage; }
    public class CollisionInstance { public DamageStruct damageStruct; }

    public class Player : ThunderBehaviour
    {
        public static bool invincibility;
        public static Player local;
        public Creature creature;
        public void Teleport(Vector3 position, Quaternion rotation, bool keepVelocity = false, bool useHeadPosition = true) { }
    }

    public class GameManager : ThunderBehaviour { public static void SetPlayerInvincibility(bool active) { } }
    public class Level : MonoBehaviour { public static Level current; }

    public class PlayerControl : ThunderBehaviour
    {
        public class Hand { public void HapticShort(float intensity, bool oneFrameCooldown = false) { } }
        public static Hand GetHand(Side side) => null;
    }

    public class Interactable : ThunderBehaviour { }
    public class Handle : Interactable { }
    public class Holder : Interactable { }
    public class RagdollPart : ThunderBehaviour { }
    public class RagdollHand : RagdollPart
    {
        public Side side;
        public Creature creature;
        public void UnGrab(bool throwing) { }
        public void Grab(Handle handle, bool teleportToHand, bool withTrigger = false) { }
    }

    public class PhysicBody
    {
        public Vector3 velocity { get => default; set { } }
        public Vector3 angularVelocity { get => default; set { } }
    }

    public class Item : ThunderEntity
    {
        public enum Owner { None = 0, Player = 1, Shopkeeper = 2 }
        public static List<Item> allActive;
        public ItemData data;
        public Holder holder;
        public RagdollHand mainHandler;
        public PhysicBody physicBody;
        public bool isBrokenPiece;
        public Handle GetMainHandle(Side side) => null;
        public void Despawn() { }
    }

    public class Creature : ThunderEntity
    {
        public delegate void DamageEvent(CollisionInstance collisionInstance, EventTime eventTime);
        public event DamageEvent OnDamageEvent;
        public static List<Creature> allActive;
        public bool isPlayer, isKilled, loaded;
        public int factionId;
        public CreatureData data;
        public RagdollHand handLeft, handRight;
        public float currentHealth { get => 0f; set { } }
        public float maxHealth { get => 0f; set { } }
        public void SetFaction(int factionId) { }
        public void Despawn() { }
    }

    public class ModManager { public class ModData { } }

    public abstract class ThunderScript
    {
        public virtual void ScriptUpdate() { }
    }
}
