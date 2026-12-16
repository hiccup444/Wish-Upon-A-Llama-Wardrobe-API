using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sniccup.Maps
{
    internal sealed class Visit : CustomMonoBehaviour
    {
        static Visit active;
        internal static string Current { get { return active ? active.route.data.id : null; } }
        internal static string Room { get { return active ? active.room.id : null; } }
        static readonly Vector2 origin = new Vector2(640, 640);
        static readonly System.Reflection.MethodInfo cancelWalk = AccessTools.Method(typeof(PlayerMovement), "CancelClickWalk");

        Route route;
        Area room;
        GameObject map;
        Scene scene, town;
        PlayerMovement hero;
        CameraMovement cameraMove;
        TimeController clock;
        BuySellAnimal cashier;
        CanvasController ui;
        Vector3 departure, cameraStart;
        bool frozen, unclamped;
        int account;
        float cooldown;
        readonly List<Renderer> hidden = new List<Renderer>();

        internal static void Begin(SceneTransition gate, Route route)
        {
            var ui = gate.canvasController;
            var player = centralController.Get("Player");
            var shop = centralController.Get("AnimalBuySell");
            var hero = player ? player.GetComponent<PlayerMovement>() : null;
            var cashier = shop ? shop.GetComponent<BuySellAnimal>() : null;
            var camera = Camera.main ? Camera.main.GetComponent<CameraMovement>() : null;
            if (hero && hero.riddenAnimal)
            {
                ui.initiateNotification("Dismount before travelling.");
                return;
            }
            if (active || !camera || camera.filmTarget != null || !hero || !hero.canMove || !cashier || cancelWalk == null)
            {
                ui.initiateNotification("You can't travel right now.");
                return;
            }
            if (cashier.playerMoney.initialValue < route.data.fare)
            {
                ui.initiateNotification("You need $" + route.data.fare + " for this trip.");
                return;
            }
            Travel.Move(delegate
            {
                if (!gate || !hero || !camera || !cashier || camera.filmTarget != null) return;
                var visit = active = hero.gameObject.AddComponent<Visit>();
                visit.hero = hero;
                visit.town = hero.gameObject.scene;
                visit.cameraMove = camera;
                visit.unclamped = camera.filmUnclamped;
                visit.cameraStart = camera.transform.position;
                visit.departure = hero.transform.position;
                visit.route = route;
                visit.ui = ui;
                visit.cashier = cashier;
                visit.account = GameSaveManager.SelectedAccountId;
                visit.clock = FindFirstObjectByType<TimeController>();
                if (visit.clock)
                {
                    visit.frozen = visit.clock.freezeClock;
                    visit.clock.freezeClock = true;
                }
                cancelWalk.Invoke(hero, null);
                visit.scene = SceneManager.CreateScene("Maps." + route.data.id);
                camera.filmTarget = visit.Focus;
                camera.filmUnclamped = true;
                visit.Enter(route.data.entry, "town");
                if (route.data.fare > 0 && !cashier.payForService(route.data.fare)) { Return(); return; }
                Destinations.Entered(route.data.id, visit.room.id);
            });
        }

        Vector2 Focus()
        {
            var p = (Vector2)hero.transform.position;
            var cam = cameraMove.GetComponent<Camera>();
            float height = cam.orthographicSize, width = height * cam.aspect;
            float w = room.rows[0].Length, h = room.rows.Length;
            return origin + new Vector2(w <= 2*width ? w/2 : Mathf.Clamp(p.x-origin.x,width,w-width),
                h <= 2*height ? -h/2 : Mathf.Clamp(p.y-origin.y,-h+height,-height));
        }

        void RestoreWeather()
        {
            foreach (var r in hidden) if (r) r.forceRenderingOff = false;
            hidden.Clear();
        }

        void ShowWeather(bool outdoors)
        {
            RestoreWeather();
            if (!cameraMove) return;
            foreach (var r in cameraMove.GetComponentsInChildren<Renderer>(true))
                if (!r.forceRenderingOff && (r.name == "LookOutBackground" || (!outdoors && r is ParticleSystemRenderer)))
                {
                    r.forceRenderingOff = true;
                    hidden.Add(r);
                }
        }

        void Enter(string id, string from)
        {
            var next = route.rooms[id];
            var door = next.stops.First(s => s.to == from);
            if (map) { map.SetActive(false); Destroy(map); }
            room = next;
            ShowWeather(!room.indoor);
            map = new GameObject(room.id, typeof(Grid));
            SceneManager.MoveGameObjectToScene(map, scene);
            map.transform.position = origin;
            Tiles.Build(map.transform, route, room);
            foreach (var stop in room.stops) Local.Build(map.transform, route, stop);
            Place(origin + new Vector2(door.x+door.arrivalX+.5f, -door.y-1.5f));
            cameraMove.transform.position = Focus();
            cooldown = Time.unscaledTime + .4f;
        }

        void Place(Vector3 point)
        {
            hero.transform.position = point;
            var body = hero.GetComponent<Rigidbody2D>();
            if (body) body.position = point;
            Physics2D.SyncTransforms();
        }

        void Update()
        {
            if (active != this || Travel.busy || room == null) return;
            var p = (Vector2)hero.transform.position - origin;
            if (account != GameSaveManager.SelectedAccountId || p.x < -1 || p.y > 1 ||
                p.x > room.rows[0].Length+1 || p.y < -room.rows.Length-1) Return();
        }

        internal static void Interact(Stop stop)
        {
            var visit = active;
            if (!visit || Travel.busy || visit.ui.open || Time.unscaledTime < visit.cooldown || !visit.room.stops.Contains(stop)) return;
            if (stop.to == "town")
            {
                visit.ui.InitiateConfirmation("Return to Llama Town?", true, null, delegate { Travel.Move(Return); });
                return;
            }
            if (stop.to != null)
            {
                Travel.Move(delegate
                {
                    if (!visit || active != visit) return;
                    visit.Enter(stop.to, visit.room.id);
                    Destinations.Entered(Current, Room);
                });
                return;
            }
            var text = stop.name + "\n" + stop.dialogue;
            var item = stop.item == null ? null : Destinations.FindItem(Current, stop.item);
            if (!item) visit.ui.initiateNotification(text);
            else visit.ui.InitiateConfirmation(text + "\nBuy " + item.DisplayName + " for $" + stop.price + "?", true, null,
                delegate { if (visit && active == visit) visit.Buy(stop, item); });
            Destinations.Spoke(Current, stop.id);
        }

        void Buy(Stop stop, Item item)
        {
            var bag = hero.playerInventory;
            if (!bag || !bag.itemDictionaryx || bag.itemDictionaryx.TryGet(item.Id) != item)
            {
                ui.initiateNotification("This item isn't available.");
                return;
            }
            if (!bag.HasRoomFor(itemState, item))
            {
                ui.initiateNotification("Your bag is full.");
                return;
            }
            if (cashier.TrySpendMoney(stop.price))
            {
                var count = bag.CountOf(item);
                try { bag.Additem(item); }
                catch (Exception e)
                {
                    Travel.Warn(e.ToString());
                    if (bag.CountOf(item) <= count)
                    {
                        cashier.RefundMoney(stop.price);
                        ui.initiateNotification("Couldn't add " + item.DisplayName + ". Your money was returned.");
                        return;
                    }
                }
                ui.initiateNotification(item.DisplayName + " added to your bag.", item: item.ItemSprite);
            }
        }

        internal static void Unloaded(Scene scene)
        {
            if (active && (scene == active.town || scene == active.scene)) Return();
        }

        void OnDestroy()
        {
            if (active == this) Return();
        }

        internal static void Return()
        {
            var visit = active;
            active = null;
            if (!visit) return;
            visit.RestoreWeather();
            if (visit.clock) visit.clock.freezeClock = visit.frozen;
            if (visit.map) visit.map.SetActive(false);
            if (visit.cameraMove)
            {
                visit.cameraMove.filmTarget = null;
                visit.cameraMove.filmUnclamped = visit.unclamped;
                visit.cameraMove.transform.position = visit.cameraStart;
            }
            if (visit.hero && visit.town.isLoaded && visit.account == GameSaveManager.SelectedAccountId)
                visit.Place(visit.departure);
            if (visit.scene.IsValid() && visit.scene.isLoaded) SceneManager.UnloadSceneAsync(visit.scene);
            Destroy(visit);
            Destinations.Left(visit.route.data.id);
        }
    }
}
