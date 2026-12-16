using UnityEngine;

namespace Sniccup.Characters
{
    internal sealed class LocalInteraction : CustomMonoBehaviour
    {
        InteractionManager nearby;

        internal static void Attach(GameObject go, string name, InteractionUtil.PromptTextType prompt, System.Action interact)
        {
            var trigger = go.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = 1.45f;
            var entity = go.AddComponent<InteractableEntity>();
            entity.targetNameOverride = name;
            entity.inputAction = inputProvider.GetInputAction("Interact");
            entity.SetPromptTextType(prompt);
            entity.RegisterOnInteractCallback(interact);
            go.AddComponent<LocalInteraction>();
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
