using UnityEngine;
using UnityEngine.Tilemaps;

namespace Sniccup.Maps
{
    internal static class Tiles
    {
        internal static void Build(Transform root, Route route, Area area)
        {
            var floor = new GameObject("Floor", typeof(Tilemap), typeof(TilemapRenderer));
            floor.transform.SetParent(root, false);
            var renderer = floor.GetComponent<TilemapRenderer>();
            // The town camera has a mountain backdrop at -2.
            renderer.sortingOrder = -1;
            int w = area.rows[0].Length, h = area.rows.Length;

            // The sheet and the map both read from the top left.
            var cells = new TileBase[w*h];
            for (int y = 0; y < h; y++)
            {
                int run = -1;
                for (int x = 0; x <= w; x++)
                {
                    if (x < w)
                    {
                        char c = area.rows[y][x];
                        cells[(h-1-y)*w+x] = route.tiles[c];
                        if (route.data.solid.IndexOf(c) >= 0)
                        {
                            if (run < 0) run = x;
                            continue;
                        }
                    }
                    if (run < 0) continue;
                    Wall(root, (run+x)*.5f, -y-.5f, x-run, 1);
                    run = -1;
                }
            }
            floor.GetComponent<Tilemap>().SetTilesBlock(new BoundsInt(0,-h,0,w,h,1), cells);
            Wall(root, -.5f,-h*.5f,1,h);
            Wall(root, w+.5f,-h*.5f,1,h);
            Wall(root, w*.5f,.5f,w+2,1);
            Wall(root, w*.5f,-h-.5f,w+2,1);
        }

        internal static void Wall(Transform root, float x, float y, float w, float h)
        {
            var box = root.gameObject.AddComponent<BoxCollider2D>();
            box.offset = new Vector2(x,y);
            box.size = new Vector2(w,h);
            root.gameObject.layer = CustomMonoBehaviour.LayerObstacle;
        }
    }

    internal sealed class Local : CustomMonoBehaviour
    {
        InteractionManager nearby;

        internal static void Build(Transform root, Route route, Stop stop)
        {
            var go = new GameObject(stop.id);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(stop.x+.5f,-stop.y-1);
            if (stop.sprite != null)
            {
                var sprite = go.AddComponent<SpriteRenderer>();
                sprite.sprite = route.art[stop.sprite];
            }
            Tiles.Wall(root, stop.x+.5f, -stop.y-.5f, .86f, .9f);
            var trigger = go.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = 1.45f;
            var entity = go.AddComponent<InteractableEntity>();
            entity.targetNameOverride = stop.name;
            entity.inputAction = inputProvider.GetInputAction("Interact");
            entity.SetPromptTextType(stop.to == null ? InteractionUtil.PromptTextType.Talk :
                stop.to == "town" ? InteractionUtil.PromptTextType.Travel : InteractionUtil.PromptTextType.Enter);
            entity.RegisterOnInteractCallback(delegate { Visit.Interact(stop); });
            go.AddComponent<Local>();
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (nearby || other.isTrigger || !PlayerExtensions.IsPlayer(other.gameObject)) return;
            nearby = other.GetComponentInChildren<InteractionManager>();
            if (nearby) nearby.RegisterInteractable(gameObject);
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (!other.isTrigger && PlayerExtensions.IsPlayer(other.gameObject)) OnDisable();
        }

        void OnDisable()
        {
            if (nearby) nearby.RemoveInteractable(gameObject);
            nearby = null;
        }
    }
}
