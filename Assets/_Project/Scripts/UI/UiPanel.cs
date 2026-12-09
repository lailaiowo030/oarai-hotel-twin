using Oarai.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Oarai.UI
{
    /// <summary>
    /// Base of every screen of the interface. A panel builds its elements once into its own layer of the
    /// UIRoot document, and rebuilds its texts when the language changes.
    /// </summary>
    public abstract class UiPanel : MonoBehaviour
    {
        protected UIRoot Root { get; private set; }
        public VisualElement Element { get; private set; }
        public bool IsOpen => Element != null && Element.style.display == DisplayStyle.Flex;
        /// <summary>Layer order inside the document (higher = in front).</summary>
        public virtual int Order => 10;
        /// <summary>True for panels that cover the whole screen and take the mouse (menus).</summary>
        public virtual bool Modal => true;

        internal void Attach(UIRoot root, VisualElement layer)
        {
            Root = root;
            Element = layer;
            Element.pickingMode = Modal ? PickingMode.Position : PickingMode.Ignore;
            Build(Element);
            Element.style.display = DisplayStyle.None;
            EventBus.Subscribe<LanguageChanged>(OnLanguage);
        }

        protected virtual void OnDestroy() => EventBus.Unsubscribe<LanguageChanged>(OnLanguage);

        void OnLanguage(LanguageChanged e)
        {
            if (Element == null) return;
            bool open = IsOpen;
            Element.Clear();
            Build(Element);
            Element.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open) OnOpened();
        }

        protected abstract void Build(VisualElement root);

        public void Open()
        {
            if (Element == null) return;
            bool was = IsOpen;
            Element.style.display = DisplayStyle.Flex;
            if (!was) OnOpened();
        }

        public void Close()
        {
            if (Element == null || !IsOpen) return;
            Element.style.display = DisplayStyle.None;
            OnClosed();
        }

        protected virtual void OnOpened() { }
        protected virtual void OnClosed() { }

        /// <summary>Full-screen dim layer with a centred card, used by menus.</summary>
        protected static VisualElement CenteredCard(VisualElement root, float width, float dim = 0.35f)
        {
            UiKit.Stretch(root);
            root.style.backgroundColor = new Color(0f, 0f, 0f, dim);
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.Center;
            var card = UiKit.Card(width);
            card.style.maxHeight = Length.Percent(92f);
            root.Add(card);
            return card;
        }

        protected static VisualElement Scroll(VisualElement parent)
        {
            var sv = new ScrollView(ScrollViewMode.Vertical);
            sv.style.flexGrow = 1f;
            sv.style.flexShrink = 1f;
            sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            parent.Add(sv);
            return sv.contentContainer;
        }
    }
}
