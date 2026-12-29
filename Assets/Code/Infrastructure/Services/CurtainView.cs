using UnityEngine;

namespace TwinWings.Infrastructure
{
   public sealed class CurtainView : MonoBehaviour
   {
      private void OnGUI()
      {
         GUI.depth = -1000;
         Color previous = GUI.color;
         GUI.color = Color.black;
         GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
         GUI.color = previous;
      }
   }
}
