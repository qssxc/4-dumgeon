namespace DungeonCore
{
    /// <summary>
    /// 메시지에 들어가는 이름 뒤에 받침에 맞는 조사를 붙인다. 예: Josa.EulReul("식량") → "식량을".
    /// 이름 끝의 괄호는 읽지 않는 것으로 보고 그 앞 글자를 따른다. 예: "무기(2티어)" → "무기(2티어)가".
    /// </summary>
    public static class Josa
    {
        private enum Final { None, Rieul, Other } // 받침: 없음 / ㄹ / 그 밖

        public static string IGa(string word) => word + (FinalOf(word) == Final.None ? "가" : "이");
        public static string EulReul(string word) => word + (FinalOf(word) == Final.None ? "를" : "을");
        public static string EunNeun(string word) => word + (FinalOf(word) == Final.None ? "는" : "은");

        /// <summary>(으)로. ㄹ 받침은 받침이 없을 때처럼 "로"를 쓴다.</summary>
        public static string EuroRo(string word) => word + (FinalOf(word) == Final.Other ? "으로" : "로");

        private static Final FinalOf(string word)
        {
            int depth = 0;
            for (int i = (word?.Length ?? 0) - 1; i >= 0; i--)
            {
                char c = word[i];
                if (c == ')') { depth++; continue; }
                if (c == '(') { depth--; continue; }
                if (depth > 0 || !char.IsLetterOrDigit(c)) continue;

                if (c >= '가' && c <= '힣')
                {
                    int final = (c - '가') % 28; // 한글 음절은 받침 28가지(0 = 없음, 8 = ㄹ) 단위로 늘어서 있다
                    return final == 0 ? Final.None : final == 8 ? Final.Rieul : Final.Other;
                }
                if (char.IsDigit(c)) return FinalOfDigit(c);

                bool spelledOut = i == 0 || !char.IsLetter(word[i - 1]); // "2M"처럼 글자 이름(엠)으로 읽는 경우
                return FinalOfLatin(char.ToLowerInvariant(c), spelledOut);
            }
            return Final.None;
        }

        private static Final FinalOfDigit(char c) => c switch
        {
            '1' or '7' or '8' => Final.Rieul, // 일, 칠, 팔
            '0' or '3' or '6' => Final.Other, // 영(십·백), 삼, 육
            _ => Final.None,
        };

        // 로마자 이름은 소리 나는 대로 어림한다 (Leuttang → 이, Yeoneo → 가)
        private static Final FinalOfLatin(char c, bool spelledOut) => c switch
        {
            'l' => Final.Rieul,
            'r' when spelledOut => Final.Rieul, // 알
            'm' or 'n' => Final.Other,
            'b' or 'c' or 'd' or 'g' or 'k' or 'p' or 't' when !spelledOut => Final.Other,
            _ => Final.None,
        };
    }
}
