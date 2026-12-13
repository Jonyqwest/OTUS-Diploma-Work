using Core.Character.Controllers;

public class JumpControllModule :IControllModule
{
    public BallCharacterController Controller { get; }
    

    public JumpControllModule(BallCharacterController controller) =>  Controller = controller;
    
    public void Run(MovementIntent intent, float dt)
    {
    }
}
