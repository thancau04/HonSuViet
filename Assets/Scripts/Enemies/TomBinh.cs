using System.Collections;
using UnityEngine;

public class TomBinh : EnemyBase
{
    protected override IEnumerator AttackRoutine()
    {
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        // 1. Báo hiệu: nhấp nháy nhẹ (hoặc đỏ đậm nếu chưa có Animator) để người chơi kịp né
        Color warnColor = animator != null ? new Color(1f, 0.72f, 0.72f, 1f) : Color.red;
        float t = 0f;
        while (t < data.telegraphTime)
        {
            t += Time.deltaTime;
            sprite.color = (Mathf.FloorToInt(t / 0.08f) % 2 == 0) ? warnColor : baseColor;
            yield return null;
        }
        sprite.color = baseColor;

        // 2. Lao tới (dừng nếu gặp mép vực/tường để không tự nhảy xuống hố), chỉ thử trúng người chơi một lần
        bool attempted = false;
        t = 0f;
        while (t < data.lungeDuration)
        {
            if (!GroundAhead(facing) || WallAhead(facing, 0.7f))
                break;
            rb.linearVelocity = new Vector2(facing * data.lungeSpeed, rb.linearVelocity.y);
            if (!attempted) attempted = TryHitPlayer();
            t += Time.deltaTime;
            yield return null;
        }
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }
}