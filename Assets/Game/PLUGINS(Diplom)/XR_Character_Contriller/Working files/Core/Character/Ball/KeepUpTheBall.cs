using UnityEngine;

// Держит объект (BallCenter) ровно, несмотря на вращение катящегося шара.
// Выполняется раньше скриптов-последователей (FallowModelFromCapsul и т.п.),
// чтобы они в этом кадре читали уже выровненный поворот.
[DefaultExecutionOrder(-100)]
public class KeepUpTheBall : MonoBehaviour
{
    void FixedUpdate()
    {
        transform.rotation = Quaternion.identity;
    }

    // Шар интерполируется каждый кадр → дочерний объект поворачивается вместе с ним.
    // Без сброса здесь модель, копирующая этот поворот, дрожит между физ. шагами.
    void Update()
    {
        transform.rotation = Quaternion.identity;
    }
}
