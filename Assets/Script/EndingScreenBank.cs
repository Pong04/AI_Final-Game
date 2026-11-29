using UnityEngine;
[System.Serializable]
public class EndingScreenArt
{
    public Texture2D background;
    public Sprite panel, character, stamp, item, ghost, gloom, header, title, home, retry;
}
public class EndingScreenBank : ScriptableObject
{
    public EndingScreenArt graduate, repeat, excellent, expelled;
    public static EndingScreenArt Load(int ending)
    {
        int number = ending >= 1 && ending <= 4 ? ending : 1;
        EndingScreenBank bank = Resources.Load<EndingScreenBank>("Endings/Ending" + number);
        return bank != null ? bank.ForEnding(number) : null;
    }
    public EndingScreenArt ForEnding(int ending)
    { return ending == 4 ? expelled : ending == 2 ? repeat : ending == 3 ? excellent : graduate; }
}
