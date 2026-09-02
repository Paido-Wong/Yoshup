using UnityEngine;

public sealed class EarthMagicUser : MonoBehaviour
{
    [SerializeField] private bool earthMagicExpert;

    public bool CanUseEarthMagic => true;
    public bool IsEarthMagicExpert => earthMagicExpert;
}
