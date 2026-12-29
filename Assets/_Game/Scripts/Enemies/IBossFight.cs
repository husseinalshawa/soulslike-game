namespace SoulsGame.Enemies
{
    // ما يشترك فيه البوسان: معركة تبدأ بعبور الضباب لا بالرصد.
    public interface IBossFight
    {
        bool FightActive { get; }
    }
}
