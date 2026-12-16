using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace WordRpg.EquipmentData
{
    public static class EquipmentImages
    {
        public static void Set(Image image,Sprite sprite)
        {
            if(image==null)return;
            image.preserveAspect=true;image.enabled=true;image.sprite=sprite;
            var placeholder=image.transform.Find("MissingEquipmentImage");
            if(sprite==null && placeholder==null)
            {
                var go=new GameObject("MissingEquipmentImage",typeof(RectTransform),typeof(TextMeshProUGUI));
                go.layer=image.gameObject.layer;go.transform.SetParent(image.transform,false);placeholder=go.transform;
                var rect=go.GetComponent<RectTransform>();rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
                var label=go.GetComponent<TextMeshProUGUI>();OpeningManager.SupportJapanese(label);
                label.text="？";label.fontSize=28;label.enableAutoSizing=true;label.fontSizeMin=12;label.fontSizeMax=28;
                label.alignment=TextAlignmentOptions.Center;label.color=new Color(.65f,.62f,.72f);label.raycastTarget=false;
            }
            image.color=sprite!=null?Color.white:new Color(.12f,.1f,.17f);
            if(placeholder!=null)placeholder.gameObject.SetActive(sprite==null);
        }
    }
}
