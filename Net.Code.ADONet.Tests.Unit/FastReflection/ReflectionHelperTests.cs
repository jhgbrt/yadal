using System;
using System.Collections.Generic;

namespace Net.Code.ADONet.Tests.Unit.FastReflection
{
    public class MyTestEntity
    {
        public string? SomeProperty { get; set; }
        public object? DbNullValueProperty { get; set; }
        public int IntProperty { get; set; }
        public int? NullableIntProperty { get; set; }
#pragma warning disable CA1822 // Mark members as static
        public string ReadOnly => "ReadOnlyValue";
        public string WriteOnly { set { } }
#pragma warning restore CA1822 // Mark members as static
    }

    public class ReflectionHelperGetterTests
    {
        private readonly MyTestEntity _entity = new MyTestEntity
        {
            DbNullValueProperty = DBNull.Value,
            SomeProperty = "Hello World",
            IntProperty = 1,
            NullableIntProperty = 2,
            WriteOnly = "WriteOnly"
        };
        private readonly IReadOnlyDictionary<string, Func<MyTestEntity, object?>> getters
            = FastReflection<MyTestEntity>.Instance.GetGettersForType();

        [Test]
        public async Task Getter_ForStringProperty_ReturnsCorrectValue()
        {
            var s = getters[nameof(MyTestEntity.SomeProperty)](_entity);
            await Assert.That(s).IsEqualTo("Hello World");
        }
        [Test]
        public async Task Getter_ForDbNullProperty_ReturnsNull()
        {
            var s = getters[nameof(MyTestEntity.DbNullValueProperty)](_entity);
            await Assert.That(s).IsNull();
        }
        [Test]
        public async Task Getter_ForNullableProperty_ReturnsValue()
        {
            var s = getters[nameof(MyTestEntity.NullableIntProperty)](_entity);
            await Assert.That(s).IsEqualTo(_entity.NullableIntProperty);
        }
        [Test]
        public async Task Getter_ForIntProperty_ReturnsValue()
        {
            var s = getters[nameof(MyTestEntity.IntProperty)](_entity);
            await Assert.That(s).IsEqualTo(_entity.IntProperty);
        }
        [Test]
        public async Task Getter_ForReadonlyProperty_ReturnsValue()
        {
            var s = getters[nameof(MyTestEntity.ReadOnly)](_entity);
            await Assert.That(s).IsEqualTo(_entity.ReadOnly);
        }
        [Test]
        public async Task Getter_ForWriteOnlyProperty_DoesNotExist()
        {
            await Assert.That(getters.Keys).DoesNotContain(nameof(MyTestEntity.WriteOnly));
        }
    }

    public class ReflectionHelperSetterTests
    {
        private readonly MyTestEntity _entity = new MyTestEntity();

        private readonly IReadOnlyDictionary<string, Action<MyTestEntity, object?>> setters = FastReflection<MyTestEntity>.Instance.GetSettersForType(MappingConvention.Default);

        [Test]
        public async Task Setter_ForStringProperty_ReturnsCorrectValue()
        {
            var s = setters[nameof(MyTestEntity.SomeProperty)];
            s(_entity, "Hello World");
            await Assert.That(_entity.SomeProperty).IsEqualTo("Hello World");
        }
        [Test]
        public async Task Setter_ForDbNullProperty_ReturnsNull()
        {
            setters[nameof(MyTestEntity.DbNullValueProperty)](_entity, new object());
            await Assert.That(_entity.DbNullValueProperty).IsNotNull();
        }
        [Test]
        public async Task Setter_ForNullableProperty_ReturnsValue()
        {
            var s = setters[nameof(MyTestEntity.NullableIntProperty)];
            s(_entity, 1);
            await Assert.That(_entity.NullableIntProperty).IsEqualTo(1);
            s(_entity, null);
            await Assert.That(_entity.NullableIntProperty).IsNull();
        }
        [Test]
        public async Task Setter_ForIntProperty_ReturnsValue()
        {
            var s = setters[nameof(MyTestEntity.IntProperty)];
            s(_entity, 1);
            await Assert.That(_entity.IntProperty).IsEqualTo(1);
        }
        [Test]
        public void Setter_ForWriteOnlyProperty_DoesNotThrow()
        {
            var s = setters[nameof(MyTestEntity.WriteOnly)];
            s(_entity, "asdf");
        }
        [Test]
        public async Task Setter_ForReadOnlyProperty_DoesNotExist()
        {
            await Assert.That(setters.Keys).DoesNotContain(nameof(MyTestEntity.ReadOnly));
        }
    }
}
