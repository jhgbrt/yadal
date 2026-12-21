using System;

namespace Net.Code.ADONet.Tests.Unit.ConvertToTests
{
    public class ConvertToRefType
    {
        [Test]
        public async Task FromNull_ShouldReturnNull()
        {
            string? result = Convert(null);
            await Assert.That(result).IsNull();
        }

        [Test]
        public async Task FromString_ShouldReturnString()
        {
            object o = "";
            var result = Convert(o);
            await Assert.That(result).IsEqualTo("");
        }

        [Test]
        public async Task FromIncompatibleType_ShouldThrow()
        {
            object o = new object();
            await Assert.That(() => Convert(o)).ThrowsExactly<InvalidCastException>();
        }

        [Test]
        public async Task FromValueType_ShouldConvertToString()
        {
            int o = 1;
            var result = Convert(o);
            await Assert.That(result).IsEqualTo("1");
        }

        [Test]
        public async Task FromNullableType_DoesNotThrow()
        {
            int? o = 1;
            await Assert.That(Convert(o)).IsEqualTo("1");
        }

        [Test]
        public async Task FromDbNull_ShouldReturnNull()
        {
            var result = Convert(DBNull.Value);
            await Assert.That(result).IsNull();
        }

        private static string? Convert(object? o) => ConvertTo<string>.From(o);
    }
}
