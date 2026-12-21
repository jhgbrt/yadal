using System;

namespace Net.Code.ADONet.Tests.Unit.ConvertToTests
{
    public class ConvertToValueType
    {
        [Test]
        public async Task FromNull_ShouldThrow()
        {
            await Assert.That(() => Convert(null)).ThrowsExactly<NullReferenceException>();
        }

        [Test]
        public async Task FromDbNull_ShouldThrow()
        {
            await Assert.That(() => Convert(DBNull.Value)).ThrowsExactly<NullReferenceException>();
        }

        [Test]
        public async Task FromString_ShouldThrow()
        {
            object o = "";
            await Assert.That(() => Convert(o)).ThrowsExactly<FormatException>();
        }

        [Test]
        public async Task FromIncompatibleRefType_ShouldThrow()
        {
            object o = new object();
            await Assert.That(() => Convert(o)).ThrowsExactly<InvalidCastException>();
        }

        [Test]
        public async Task FromCompatibleValueType_ShouldReturnValue()
        {
            int o = 1;
            var result = Convert(o);
            await Assert.That(result).IsEqualTo(1);
        }

        [Test]
        public async Task FromCompatibleNullableType_ShouldReturnValue()
        {
            int? o = 1;
            var result = Convert(o);
            await Assert.That(result).IsEqualTo(1);
        }

        private static int Convert(object? o) => ConvertTo<int>.From(o);
    }
}
