using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Fengshen
{
    /// <summary>屏幕顶部的横向斗气槽，左端阴阳盘可点击打开必杀与移阵窗口。斗气满时阴阳盘发光。</summary>
    public class FengshenFuryGauge : MonoBehaviour
    {
        public Image fill;
        public Image glow;
        public Button medallionButton;
        public Text valueText;
        public RectTransform taiji; // 阴阳图案，垫在镂空的槽框下面

        public event Action Clicked;

        private int _value;
        private int _max = 100;
        private float _spinGlow;

        private void Awake()
        {
            medallionButton.onClick.AddListener(() => Clicked?.Invoke());
        }

        public void SetValue(int value, int max)
        {
            _value = Mathf.Clamp(value, 0, max);
            _max = max;
        }

        public void Add(int delta) => SetValue(_value + delta, _max);

        public void ResetSpin()
        {
            taiji.localRotation = Quaternion.identity;
            _spinGlow = 0f;
        }

        /// <summary>阴阳图案转动一圈：负角度为顺时针。</summary>
        public IEnumerator Spin(float degrees, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float p = t / seconds;
                float bump = Mathf.Sin(p * Mathf.PI);
                taiji.localEulerAngles = new Vector3(0f, 0f, degrees * Mathf.SmoothStep(0f, 1f, p));
                _spinGlow = bump;
                yield return null;
            }
            ResetSpin();
        }

        private void Update()
        {
            fill.fillAmount = Mathf.MoveTowards(fill.fillAmount, _value / (float)_max, Time.deltaTime * 0.8f);
            valueText.text = $"{Mathf.RoundToInt(fill.fillAmount * _max)} / {_max}"; // 数字跟着槽一起走
            var c = glow.color;
            c.a = Mathf.Max(_spinGlow, _value >= _max ? 0.6f + 0.4f * Mathf.Sin(Time.time * 5f) : 0f);
            glow.color = c;
        }
    }
}
