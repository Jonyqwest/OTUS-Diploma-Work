using TMPro;
using UnityEngine;

namespace Multiplayer
{
    public class LoggerView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _text;

        public void SetMessage(string value)
        {
            _text.text = value;
        }
    }
}