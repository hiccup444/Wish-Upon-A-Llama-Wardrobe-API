using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using Sniccup.Characters;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sniccup.Maps
{
    internal sealed partial class Visit : CustomMonoBehaviour
    {
        static Visit active;
        internal static string Current { get { return active ? active.route.data.id : null; } }
        internal static string Room { get { return active ? active.room.id : null; } }
        static readonly Vector2 origin = new Vector2(640, 640);
        static readonly System.Reflection.MethodInfo cancelWalk = AccessTools.Method(typeof(PlayerMovement), "CancelClickWalk");

        readonly Scenery scenery = new Scenery();
        readonly HashSet<string> missing = new HashSet<string>();
        bool arrived;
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
                visit.scenery.Load(route);
                visit.clock = FindFirstObjectByType<TimeController>();
                if (visit.clock)
                {
                    visit.frozen = visit.clock.freezeClock;
                    visit.clock.freezeClock = true;
                }
                visit.scene = SceneManager.CreateScene("Maps." + route.data.id);
                camera.filmTarget = visit.Focus;
                camera.filmUnclamped = true;
                visit.Enter(route.data.entry, "town");
                if (route.data.fare > 0 && !cashier.payForService(route.data.fare)) { Return(); return; }
                visit.arrived = true;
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
            Tiles.Build(map.transform, scenery, route.data.solid, room);
            foreach (var stop in room.stops) AddStop(stop);
            Place(origin + new Vector2(door.x+door.arrivalX+.5f, -door.y-1.5f));
            cameraMove.transform.position = Focus();
            cooldown = Time.unscaledTime + .4f;
        }

        void AddStop(Stop stop)
        {
            var go = new GameObject(stop.id);
            go.transform.SetParent(map.transform, false);
            go.transform.localPosition = new Vector3(stop.x+.5f, -stop.y-1);
            var picture = scenery.Picture(route, stop.sprite);
            if (picture) go.AddComponent<SpriteRenderer>().sprite = picture;
            Tiles.Wall(map.transform, stop.x+.5f, -stop.y-.5f, .86f, .9f);
            var prompt = stop.to == null ? InteractionUtil.PromptTextType.Talk :
                stop.to == "town" ? InteractionUtil.PromptTextType.Travel : InteractionUtil.PromptTextType.Enter;
            LocalInteraction.Attach(go, stop.name, prompt, () => Interact(stop));
        }

        void Place(Vector3 point)
        {
            StopWalking();
            cancelWalk.Invoke(hero, null);
            paths = null;
            hero.transform.position = point;
            var body = hero.GetComponent<Rigidbody2D>();
            if (body) body.position = point;
            Physics2D.SyncTransforms();
        }

        void Update()
        {
            if (active != this || Travel.busy || room == null) return;
            if (steps.Count != 0 && (ui.open || Time.timeScale == 0)) StopWalking();
            var p = (Vector2)hero.transform.position - origin;
            if (account != GameSaveManager.SelectedAccountId || p.x < -1 || p.y > 1 ||
                p.x > room.rows[0].Length+1 || p.y < -room.rows.Length-1) Return();
        }

        internal static void Interact(Stop stop)
        {
            var visit = active;
            if (!visit || Travel.busy || visit.ui.open || Time.unscaledTime < visit.cooldown || !visit.room.stops.Contains(stop)) return;
            visit.StopWalking();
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
            visit.Talk(stop);
            visit.Record(stop, false);
            Destinations.Spoke(Current, stop.id);
        }

        void Record(Stop stop, bool purchase)
        {
            if (account != GameSaveManager.SelectedAccountId) return;
            var book = Conversations.For(route);
            if (book != null) book.Record(room.id + "/" + stop.id, purchase);
        }

        void Talk(Stop stop)
        {
            var text = stop.name + "\n" + Conversations.Greeting(route, room, stop);
            if (stop.stock == null)
            {
                ui.initiateNotification(text);
                return;
            }

            var offers = new List<Offer>(stop.stock.Length);
            var labels = new List<string>(stop.stock.Length);
            var icons = new List<Sprite>(stop.stock.Length);
            foreach (var offer in stop.stock)
            {
                var item = Find(offer);
                if (!item)
                {
                    if (missing.Add(offer.item)) Travel.Warn(Current + "/" + stop.id + ": couldn't find " + offer.item);
                    continue;
                }
                if (!ForSale(offer, item)) continue;
                offers.Add(offer);
                icons.Add(item.ItemSprite);
                labels.Add("Buy " + item.DisplayName + " for $" + offer.price + "?");
            }
            if (offers.Count == 0) ui.initiateNotification(text + "\nNothing for sale today.");
            else if (offers.Count == 1)
                ui.InitiateConfirmation(text + "\n" + labels[0], true, null, () => Buy(stop, offers[0]));
            else ChoicePrompt.Open(ui, labels.ToArray(), index => Buy(stop, offers[index-1]), icons.ToArray(), text + "\n");
        }

        Item Find(Offer offer)
        {
            return offer.item.StartsWith("item/", StringComparison.Ordinal)
                ? Items.ItemCatalog.Find(offer.item) : Destinations.FindItem(route.data.id, offer.item);
        }

        static bool ForSale(Offer offer, Item item)
        {
            return Items.TownShops.Unlocked(item) && Wardrobe.Plugin.Meets(offer.unlock);
        }

        void Buy(Stop stop, Offer offer)
        {
            if (!this || active != this || !hero || !cashier || account != GameSaveManager.SelectedAccountId ||
                !room.stops.Contains(stop)) return;
            var item = Find(offer);
            if (!item || !ForSale(offer, item))
            {
                ui.initiateNotification("That's no longer for sale.");
                return;
            }
            if (!Items.Purchase.Buy(ui, cashier, hero.playerInventory, itemState, item, offer.price)) return;
            Record(stop, true);
            Destinations.Sold(route.data.id, stop.id, item.Id, offer.price);
        }

        internal static void Failed()
        {
            var ui = active ? active.ui : null;
            Return();
            if (ui) ui.initiateNotification("Couldn't load this area. Check the map pack and restart the game.");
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
            try
            {
                visit.StopWalking();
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
            }
            finally
            {
                visit.scenery.Dispose();
                Destroy(visit);
                if (visit.arrived) Destinations.Left(visit.route.data.id);
            }
        }
    }
}
