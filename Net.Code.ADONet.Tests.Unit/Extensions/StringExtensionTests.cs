
namespace Net.Code.ADONet.Tests.Unit.Extensions
{
    public class StringExtensionTests
    {
        [Test]
        public async Task ToUpperRemoveSpecialChars_NullInput_ReturnsNull()
        {
            // The extensions are declared on string, and accept null.
            string s = null!;
            await Assert.That(s.ToUpperRemoveSpecialChars()).IsNull();
        }
        [Test]
        public async Task ToUpperRemoveSpecialChars_EmptyInput_ReturnsNull()
        {
            string s = string.Empty;
            await Assert.That(s.ToUpperRemoveSpecialChars()).IsEqualTo(string.Empty);
        }
        [Test]
        public async Task ToUpperRemoveSpecialChars_SingleWord_ReturnsWordToUpper()
        {
            const string s = "abc";
            await Assert.That(s.ToUpperRemoveSpecialChars()).IsEqualTo("ABC");
        }

        [Test]
        public async Task ToUpperRemoveSpecialChars_RemovesNonLetterOrDigits()
        {
            const string s = "aBc!@#DeF_012[]";
            await Assert.That(s.ToUpperRemoveSpecialChars()).IsEqualTo("ABCDEF012");
        }
        [Test]
        public async Task ToPascalCase_NullInput_ReturnsEmpty()
        {
            // The extensions are declared on string, and accept null.
            string s = null!;
            await Assert.That(s.ToPascalCase()).IsEmpty();
        }
        [Test]
        public async Task ToPascalCase_EmptyInput_ReturnsNull()
        {
            string s = string.Empty;
            await Assert.That(s.ToPascalCase()).IsEqualTo(string.Empty);
        }
        [Test]
        public async Task ToPascalCase_SingleWord_ReturnsWordToUpper()
        {
            const string s = "WORD";
            await Assert.That(s.ToPascalCase()).IsEqualTo("Word");
        }
        [Test]
        public async Task ToPascalCase_SingleLowerWord_ReturnsWordToUpper()
        {
            const string s = "word";
            await Assert.That(s.ToPascalCase()).IsEqualTo("Word");
        }

        [Test]
        public async Task ToPascalCase_RemovesNonLetterOrDigits()
        {
            const string s = "SOME_WORD";
            await Assert.That(s.ToPascalCase()).IsEqualTo("SomeWord");
        }
        [Test]
        public async Task ToPascalCase_LowerCase_RemovesNonLetterOrDigits()
        {
            const string s = "some_word";
            await Assert.That(s.ToPascalCase()).IsEqualTo("SomeWord");
        }

        [Test]
        public async Task PascalCaseToSentence()
        {
            const string pascalCase = "SomeSentenceBlah";
            await Assert.That(pascalCase.PascalCaseToSentence()).IsEqualTo("Some Sentence Blah");
        }
        [Test]
        public async Task PascalCaseToUpperWithUnderscores()
        {
            const string pascalCase = "SomeSentenceBlah";
            await Assert.That(pascalCase.ToUpperWithUnderscores()).IsEqualTo("SOME_SENTENCE_BLAH");
        }
        [Test]
        [Arguments("OrderID", "ORDER_ID")]
        [Arguments("XMLParser", "XML_PARSER")]
        [Arguments("Address2Line", "ADDRESS2_LINE")]
        [Arguments("Id", "ID")]
        [Arguments("ID", "ID")]
        [Arguments("A", "A")]
        [Arguments("", "")]
        public async Task ToUpperWithUnderscores_KeepsRunsOfCapitalsTogether(string name, string expected)
            => await Assert.That(name.ToUpperWithUnderscores()).IsEqualTo(expected);
        [Test]
        public async Task PascalCaseToLowerWithUnderscores()
        {
            const string pascalCase = "SomeSentenceBlah";
            await Assert.That(pascalCase.ToLowerWithUnderscores()).IsEqualTo("some_sentence_blah");
        }
    }

    public static class ExtensionsUnderDevelopment
    {
    }
}
