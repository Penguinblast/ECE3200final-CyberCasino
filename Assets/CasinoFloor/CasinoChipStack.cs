using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
// A chip pile owns a pool, so repeated HUD refreshes do not rebuild the UI hierarchy.
internal sealed class CasinoChipStack : MonoBehaviour {
 readonly List<Image> chips=new List<Image>();int previous=-1;bool initialized;
 internal void SetAmount(int amount){
  amount=Mathf.Max(0,amount);if(previous==amount)return;previous=amount;
  if(!initialized){initialized=true;for(int i=transform.childCount-1;i>=0;i--){var child=transform.GetChild(i);child.gameObject.SetActive(false);if(Application.isPlaying)Destroy(child.gameObject);else DestroyImmediate(child.gameObject);}}
  int count=Mathf.Min(1000,Mathf.CeilToInt(amount/5f));
  var rect=(RectTransform)transform;float scale=Mathf.Max(.1f,rect.rect.width/48f);int columns=Mathf.Max(1,Mathf.CeilToInt(count/12f));float width=Mathf.Min(18,80f/columns);
  while(chips.Count<count){var token=new GameObject("Chip",typeof(RectTransform),typeof(Image));token.transform.SetParent(transform,false);var image=token.GetComponent<Image>();image.raycastTarget=false;chips.Add(image);}
  for(int i=0;i<chips.Count;i++){chips[i].gameObject.SetActive(i<count);if(i>=count)continue;var token=chips[i].rectTransform;token.anchorMin=token.anchorMax=token.pivot=new Vector2(0,1);token.anchoredPosition=new Vector2(i/12*width*scale,(-24+i%12*3)*scale);token.sizeDelta=new Vector2(Mathf.Max(1,width-1)*scale,4*scale);chips[i].color=i%2==0?new Color(.75f,.3f,.18f):new Color(.9f,.7f,.3f);}
 }
 internal static void Render(GameObject root,int amount){if(!root)return;var stack=root.GetComponent<CasinoChipStack>();if(!stack)stack=root.AddComponent<CasinoChipStack>();stack.SetAmount(amount);}
}
