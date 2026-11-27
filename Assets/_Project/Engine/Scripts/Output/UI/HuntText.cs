namespace ArHunt
{
    /// <summary>
    /// The shared prompts a product may reword: HuntSession.Wording is asked with these texts and answers with the
    /// product's own. The engine's screens and a product's wording table both name them here, so that correcting a
    /// sentence in one place cannot silently part the two.
    /// </summary>
    public static class HuntText
    {
        public const string SayIt = "말해 보세요",
            Listening = "음성을 입력받고 있어요",
            NotHeard = "알아듣지 못했어요. 등록할 말을 다시 말해 주세요.",
            SayTheWord = "놀래킬 말을 한 번 말해 주세요.",
            RegisterWord = "몰이에 사용할 말을 등록해요.",
            TryAgain = "단어 칸을 누르면 다시 시험해요",
            Inventory = "인벤토리",
            Shine = "비추기",
            NoItems = "쓸 수 있는 아이템이 없어요";

        /// <summary>The practice runs for PhoneVoiceInput.PracticeSeconds; the prompt says that number.</summary>
        public static readonly string TryForSeconds =
            $"단어 칸을 누르면 {PhoneVoiceInput.PracticeSeconds}초 동안 시험해요";
    }
}
