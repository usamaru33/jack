using BlockClimber.Core.Mock;
using UnityEngine;

namespace BlockClimber.Game.MockBasic
{
    /// <summary>
    /// ブロック1つ（Block.prefab）。Square スプライトに色を付け、残りHPを数字で出すだけ。
    /// 原点はブロックの左上（モックの x と上面）。
    /// </summary>
    public sealed class BasicBlock : MonoBehaviour
    {
        [SerializeField] SpriteRenderer body;
        [SerializeField] TextMesh hpLabel;
        [SerializeField] Color normalColor = new Color(0.45f, 0.7f, 1f);
        [SerializeField] Color hardColor = new Color(1f, 0.65f, 0.2f);
        [SerializeField] Color baseColor = new Color(0.6f, 0.6f, 0.65f);
        [SerializeField] Color lastHitColor = new Color(1f, 0.3f, 0.3f);

        int _shownHp = -1;

        public int Id { get; private set; }
        public MockBlockType Type { get; private set; }

        /// <summary>配置データに合わせて位置・大きさ・色を決める。pixelsPerUnit はモックの px → ユニット。</summary>
        public void Setup(MockBlockData data, float pixelsPerUnit)
        {
            Id = data.Id;
            Type = data.Type;
            name = $"Block{data.Id} L{data.Layer} C{data.Column} {data.Type}";
            transform.localPosition = new Vector3(data.X / pixelsPerUnit, data.Top / pixelsPerUnit, 0f);

            var width = data.Width / pixelsPerUnit;
            var height = data.Height / pixelsPerUnit;
            var spriteSize = body.sprite.bounds.size;
            body.transform.localPosition = new Vector3(width / 2f, -height / 2f, 0f);
            body.transform.localScale = new Vector3(width / spriteSize.x, height / spriteSize.y, 1f);
            hpLabel.transform.localPosition = new Vector3(width / 2f, -height / 2f, 0f);
            _shownHp = -1;
            SetHp(data.MaxHp);
        }

        /// <summary>残りHPを表示する。0 なら消す。</summary>
        public void SetHp(int hp)
        {
            if (hp == _shownHp) return;
            _shownHp = hp;
            gameObject.SetActive(hp > 0);
            if (hp <= 0) return;
            body.color = hp == 1 ? lastHitColor : Type == MockBlockType.Hard ? hardColor : Type == MockBlockType.Base ? baseColor : normalColor;
            hpLabel.text = hp.ToString();
        }

        /// <summary>フォントの絵が作り直されたら文字を作り直す（TextMesh は自動では直らない）。</summary>
        public void RefreshLabel()
        {
            var text = hpLabel.text;
            hpLabel.text = string.Empty;
            hpLabel.text = text;
        }
    }
}
