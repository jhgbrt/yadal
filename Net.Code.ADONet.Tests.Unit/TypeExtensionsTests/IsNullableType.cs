using System;


namespace Net.Code.ADONet.Tests.Unit.TypeExtensionsTests
{
    public class DBNullHelperTests
    {
        [Test]
        public async Task IsNullable_ForNullableType_ShouldBeFalse()
        {
            await Assert.That(typeof(int?).IsNullableType()).IsTrue();
        }

        [Test]
        public async Task IsNullable_ForValueType_ShouldBeFalse()
        {
            await Assert.That(typeof(int).IsNullableType()).IsFalse();
        }

        [Test]
        public async Task IsNullable_ForReferenceType_ShouldBeFalse()
        {
            await Assert.That(typeof(string).IsNullableType()).IsFalse();
        }

        [Test]
        public async Task IsNull_NullObject_ShouldBeTrue()
        {
            object? o = null;
            await Assert.That(DBNullHelper.IsNull(o)).IsTrue();
        }

        [Test]
        public async Task IsNull_DBNullValue_ShouldBeTrue()
        {
            await Assert.That(DBNullHelper.IsNull(DBNull.Value)).IsTrue();
        }

        [Test]
        public async Task IsNull_NonNullObject_ShouldBeFalse()
        {
            object o = new object();
            await Assert.That(DBNullHelper.IsNull(o)).IsFalse();
        }

        [Test]
        public async Task IsNull_ValueType_ShouldBeFalse()
        {
            int i = 0;
            await Assert.That(DBNullHelper.IsNull(i)).IsFalse();
        }

        [Test]
        public async Task IsNull_NullNullableValue_ShouldBeTrue()
        {
            int? i = null;
            await Assert.That(DBNullHelper.IsNull(i)).IsTrue();
        }

        [Test]
        public async Task IsNull_NonNullNullableValue_ShouldBeFalse()
        {
            int? i = 0;
            await Assert.That(DBNullHelper.IsNull(i)).IsFalse();
        }

        [Test]
        public async Task FromDb_DBNullValue_ShouldBeNull()
        {
            object? o = DBNullHelper.FromDb(DBNull.Value);
            await Assert.That(o).IsNull();
        }

        [Test]
        public async Task FromDb_NullReference_ShouldBeNull()
        {
            object? input = null;
            // ReSharper disable ConditionIsAlwaysTrueOrFalse
            object? o = DBNullHelper.FromDb(input);
            // ReSharper restore ConditionIsAlwaysTrueOrFalse
            await Assert.That(o).IsNull();
        }

        [Test]
        public async Task FromDb_NonNullString_ShouldStaySame()
        {
            object input = "xyz";
            object? o = DBNullHelper.FromDb(input);
            await Assert.That(o).IsEqualTo(input);
        }

        [Test]
        public async Task FromDb_BoxedInteger_ShouldStaySame()
        {
            object input = 1;
            object? o = DBNullHelper.FromDb(input);
            await Assert.That(o).IsEqualTo(input);
        }

        [Test]
        public async Task ToDb_DBNullValue_ShouldStayDBNull()
        {
            object o = DBNullHelper.ToDb(DBNull.Value);
            await Assert.That(o).IsEqualTo(DBNull.Value);
        }

        [Test]
        public async Task ToDb_NullReference_ShouldBecomeDBNull()
        {
            object? input = null;
            // ReSharper disable ConditionIsAlwaysTrueOrFalse
            object o = DBNullHelper.ToDb(input);
            // ReSharper restore ConditionIsAlwaysTrueOrFalse
            await Assert.That(o).IsEqualTo(DBNull.Value);
        }

        [Test]
        public async Task ToDb_NonNullString_ShouldStaySame()
        {
            object input = "xyz";
            object o = DBNullHelper.ToDb(input);
            await Assert.That(o).IsEqualTo(input);
        }

        [Test]
        public async Task ToDb_BoxedInteger_ShouldStaySame()
        {
            var input = 1;
            object o = DBNullHelper.ToDb(input);
            await Assert.That(o).IsEqualTo(input);
        }

        [Test]
        public async Task ToDb_NullNullableInteger_ShouldBecomeDBNull()
        {
            int? value = null;
            // ReSharper disable ExpressionIsAlwaysNull
            object? input = value;
            object o = DBNullHelper.ToDb(input);
            // ReSharper enable ExpressionIsAlwaysNull
            await Assert.That(o).IsEqualTo(DBNull.Value);
        }
    }
}
