using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace DungeonCore.Tests
{
    /// <summary>
    /// 메시지 로그가 같은 메시지를 합치고 줄 수를 지키는지, 이름 뒤 조사가 받침에 맞는지 확인한다.
    /// (UI 타입은 Assembly-CSharp에 있어 리플렉션으로 부른다)
    /// </summary>
    public class MessageLogTests
    {
        [TestCase("IGa", "무기", "무기가")]
        [TestCase("IGa", "빨간 물약", "빨간 물약이")]
        [TestCase("EulReul", "식량", "식량을")]
        [TestCase("EulReul", "철 열쇠", "철 열쇠를")]
        [TestCase("EunNeun", "강화 주문서", "강화 주문서는")]
        [TestCase("EunNeun", "화염포션", "화염포션은")]
        [TestCase("EuroRo", "철 열쇠", "철 열쇠로")]       // 받침 없음
        [TestCase("EuroRo", "연필", "연필로")]             // ㄹ 받침
        [TestCase("EuroRo", "주먹", "주먹으로")]           // 그 밖의 받침
        [TestCase("IGa", "+1 무기(2티어)", "+1 무기(2티어)가")] // 괄호 앞 글자를 따른다
        [TestCase("EunNeun", "-1 수호반지 (저주)", "-1 수호반지 (저주)는")]
        [TestCase("IGa", "Yeoneo", "Yeoneo가")]
        [TestCase("IGa", "Leuttang", "Leuttang이")]
        [TestCase("IGa", "Yeoneo 2M", "Yeoneo 2M이")]      // 엠
        [TestCase("IGa", "", "가")]
        public void Josa_FollowsTheFinalConsonant(string method, string word, string expected)
        {
            Assert.AreEqual(expected, GameType("Josa").GetMethod(method).Invoke(null, new object[] { word }));
        }

        [Test]
        public void Add_MergesOnlyTheSameMessageInARow()
        {
            var texts = TextsAfter("가", "가", "나", "가", "가", "가");
            CollectionAssert.AreEqual(new[] { "가 x2", "나", "가 x3" }, texts);
        }

        [Test]
        public void Add_KeepsTheNewestLines()
        {
            var messages = Enumerable.Range(0, 30).Select(i => $"메시지 {i}").ToArray();
            var texts = TextsAfter(messages);
            Assert.Greater(texts.Length, 1);
            CollectionAssert.AreEqual(messages.Skip(messages.Length - texts.Length), texts);
            Assert.Less(texts.Length, messages.Length);
        }

        /// <summary>메시지를 차례로 넣은 뒤 로그에 남은 글 (오래된 것부터).</summary>
        private static string[] TextsAfter(params string[] messages)
        {
            var type = GameType("MessageLog");
            var go = new GameObject("MessageLogTest");
            try
            {
                var log = go.AddComponent(type);
                var add = type.GetMethod("Add");
                foreach (var message in messages) add.Invoke(log, new object[] { message, Color.white });

                var entries = (IEnumerable)type.GetField("entries", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(log);
                return entries.Cast<object>().Select(e => (string)e.GetType().GetField("text").GetValue(e)).ToArray();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static Type GameType(string name) => Type.GetType($"DungeonCore.{name}, Assembly-CSharp", throwOnError: true);
    }
}
