namespace Escape.Items
{
    public enum ItemType
    {
        Wire,
        Battery,
        Cloth,
        Lighter,
        Crowbar,
        Smoke,            // 천 + 라이터 = 연막
        Flashlight,       // 항상 가지고 있는 기본 아이템 (조합 대상)
        SpareFlashlight,  // 서랍에서 찾는 예비 손전등 (배터리가 다하면 교체)
        Piece0,           // 탈출 열쇠 조각: 지하2
        Piece1,           // 지하1
        Piece2,           // 1층
        Piece3,           // 2층
        Piece4,           // 3층
        MasterKey,        // 조각 5개를 합친 탈출 열쇠
        SecurityCard,     // 간호사실의 직원 출입카드 (엘리베이터 잠금 해제)
        // 잡동사니: 서랍에서 나오면 전부 주울 수 있지만 조합에는 쓰이지 않는다 (저장 파일 호환 때문에 맨 뒤에 둔다)
        PillBottle,       // 약병
        Syringe,          // 주사기
        BandageRoll,      // 붕대
        Notebook,         // 수첩
        Scalpel,          // 메스
    }

    public static class ItemInfo
    {
        public static string Label(ItemType t)
        {
            switch (t)
            {
                case ItemType.Wire: return "전선";
                case ItemType.Battery: return "배터리";
                case ItemType.Cloth: return "천";
                case ItemType.Lighter: return "라이터";
                case ItemType.Crowbar: return "쇠막대";
                case ItemType.Smoke: return "연막";
                case ItemType.Flashlight: return "손전등";
                case ItemType.SpareFlashlight: return "예비 손전등";
                case ItemType.Piece0: return "탈출 열쇠 조각 (지하2)";
                case ItemType.Piece1: return "탈출 열쇠 조각 (지하1)";
                case ItemType.Piece2: return "탈출 열쇠 조각 (1층)";
                case ItemType.Piece3: return "탈출 열쇠 조각 (2층)";
                case ItemType.Piece4: return "탈출 열쇠 조각 (3층)";
                case ItemType.MasterKey: return "탈출 열쇠";
                case ItemType.SecurityCard: return "직원 출입카드";
                case ItemType.PillBottle: return "약병";
                case ItemType.Syringe: return "주사기";
                case ItemType.BandageRoll: return "붕대";
                case ItemType.Notebook: return "수첩";
                case ItemType.Scalpel: return "메스";
                default: return t.ToString();
            }
        }

        /// <summary>쓸 데 없는 잡동사니인가 (줍기만 하고 조합에는 쓰이지 않는다).</summary>
        public static bool IsJunk(ItemType t) => t >= ItemType.PillBottle && t <= ItemType.Scalpel;

        public static readonly ItemType[] JunkTypes = { ItemType.PillBottle, ItemType.Syringe, ItemType.BandageRoll, ItemType.Notebook, ItemType.Scalpel };

        /// <summary>예전 저장 파일의 잡동사니 이름(모델 이름) → 아이템 종류.</summary>
        public static ItemType FromJunkName(string name)
        {
            switch (name)
            {
                case "Syringe": return ItemType.Syringe;
                case "BandageRoll": return ItemType.BandageRoll;
                case "Notebook": return ItemType.Notebook;
                case "Scalpel": return ItemType.Scalpel;
                default: return ItemType.PillBottle;
            }
        }

        public static bool IsPiece(ItemType t) => t >= ItemType.Piece0 && t <= ItemType.Piece4;

        public static ItemType PieceForFloor(int floor) => (ItemType)((int)ItemType.Piece0 + floor);
    }

    /// <summary>컨테이너 안에 들어갈 물건. 방 열쇠는 keyId로 어느 문의 열쇠인지 구분한다.</summary>
    public class ItemDrop
    {
        public ItemType? Type;      // null이면 방 열쇠
        public string KeyId;        // 방 열쇠일 때 문 번호 (예: "2F-3")

        public static ItemDrop Item(ItemType t) => new ItemDrop { Type = t };
        public static ItemDrop RoomKey(string id) => new ItemDrop { Type = null, KeyId = id };
        /// <summary>예전 저장 파일의 잡동사니(이름) 칸을 줍을 수 있는 아이템으로 바꾼다.</summary>
        public static ItemDrop Junk(string name) => Item(ItemInfo.FromJunkName(name));
    }
}
