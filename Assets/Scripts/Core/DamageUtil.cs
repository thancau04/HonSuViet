using UnityEngine;

public static class DamageUtil
{
    public static int CalcDamage(float baseDmg, float comboMul,
                                 bool crit, float critMul, int armor)
    {
        float dmg = baseDmg * comboMul * (crit ? critMul : 1f);
        return Mathf.Max(1, Mathf.RoundToInt(dmg - armor));
    }
}
