using Core.Character.Controllers;

public interface IControllModule{
    BallCharacterController Controller { get; }
    public void Run(MovementIntent intent, float dt);
}