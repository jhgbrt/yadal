using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Net.Code.ADONet.Tests.Unit.Extensions.Experimental
{
    class MyEntityWithGeneratedId
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
    }

    class MyEntity
    {
        public int MyEntityId { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
    }
    class MyEntityWithCompositeKey
    {
        [Key]
        public string? Parent { get; set; }
        [Key]
        public string? Name { get; set; }
        public string? Description { get; set; }
    }


    public class QueryGeneratorTestsForEntityWithDatabaseGeneratedId
    {
        Query query = QueryFactory<MyEntityWithGeneratedId>.Get(MappingConvention.Default);

        [Test]
        public async Task Insert()
        {
            var sql = query.Insert;
            await Assert.That(sql).IsEqualTo("INSERT INTO MyEntityWithGeneratedId (Name, Description) VALUES (@Name, @Description)");
        }
        [Test]
        public async Task Delete()
        {
            var sql = query.Delete;
            await Assert.That(sql).IsEqualTo("DELETE FROM MyEntityWithGeneratedId WHERE Id = @Id");
        }
        [Test]
        public async Task Update()
        {
            var sql = query.Update;
            await Assert.That(sql).IsEqualTo("UPDATE MyEntityWithGeneratedId SET Name = @Name, Description = @Description WHERE Id = @Id");
        }
        [Test]
        public async Task Select()
        {
            var sql = query.Select;
            await Assert.That(sql).IsEqualTo("SELECT Id, Name, Description FROM MyEntityWithGeneratedId WHERE Id = @Id");
        }
        [Test]
        public async Task SelectAll()
        {
            var sql = query.SelectAll;
            await Assert.That(sql).IsEqualTo("SELECT Id, Name, Description FROM MyEntityWithGeneratedId");
        }
        [Test]
        public async Task Count()
        {
            var sql = query.Count;
            await Assert.That(sql).IsEqualTo("SELECT COUNT(*) FROM MyEntityWithGeneratedId");
        }
    }


    public class QueryGeneratorTestsForEntityOracleConvention
    {
        Query query = QueryFactory<MyEntity>.Get(DbConfig.FromProviderName("Oracle").MappingConvention);

        [Test]
        public async Task Insert()
        {
            var sql = query.Insert;
            await Assert.That(sql).IsEqualTo("INSERT INTO MY_ENTITY (MY_ENTITY_ID, NAME, DESCRIPTION) VALUES (:MyEntityId, :Name, :Description)");
        }
        [Test]
        public async Task Delete()
        {
            var sql = query.Delete;
            await Assert.That(sql).IsEqualTo("DELETE FROM MY_ENTITY WHERE MY_ENTITY_ID = :MyEntityId");
        }
        [Test]
        public async Task Update()
        {
            var sql = query.Update;
            await Assert.That(sql).IsEqualTo("UPDATE MY_ENTITY SET NAME = :Name, DESCRIPTION = :Description WHERE MY_ENTITY_ID = :MyEntityId");
        }
        [Test]
        public async Task Select()
        {
            var sql = query.Select;
            await Assert.That(sql).IsEqualTo("SELECT MY_ENTITY_ID, NAME, DESCRIPTION FROM MY_ENTITY WHERE MY_ENTITY_ID = :MyEntityId");
        }
        [Test]
        public async Task SelectAll()
        {
            var sql = query.SelectAll;
            await Assert.That(sql).IsEqualTo("SELECT MY_ENTITY_ID, NAME, DESCRIPTION FROM MY_ENTITY");
        }
        [Test]
        public async Task Count()
        {
            var sql = query.Count;
            await Assert.That(sql).IsEqualTo("SELECT COUNT(*) FROM MY_ENTITY");
        }
    }

    public class QueryGeneratorTestsForDefaultEntity
    {
        Query query = QueryFactory<MyEntity>.Get(DbConfig.FromProviderName("Npgsql").MappingConvention);

        [Test]
        public async Task Insert()
        {
            var sql = query.Insert;
            await Assert.That(sql).IsEqualTo("INSERT INTO my_entity (my_entity_id, name, description) VALUES (@MyEntityId, @Name, @Description)");
        }
        [Test]
        public async Task Delete()
        {
            var sql = query.Delete;
            await Assert.That(sql).IsEqualTo("DELETE FROM my_entity WHERE my_entity_id = @MyEntityId");
        }
        [Test]
        public async Task Update()
        {
            var sql = query.Update;
            await Assert.That(sql).IsEqualTo("UPDATE my_entity SET name = @Name, description = @Description WHERE my_entity_id = @MyEntityId");
        }
        [Test]
        public async Task Select()
        {
            var sql = query.Select;
            await Assert.That(sql).IsEqualTo("SELECT my_entity_id, name, description FROM my_entity WHERE my_entity_id = @MyEntityId");
        }
        [Test]
        public async Task SelectAll()
        {
            var sql = query.SelectAll;
            await Assert.That(sql).IsEqualTo("SELECT my_entity_id, name, description FROM my_entity");
        }
        [Test]
        public async Task Count()
        {
            var sql = query.Count;
            await Assert.That(sql).IsEqualTo("SELECT COUNT(*) FROM my_entity");
        }
    }

    public class QueryGeneratorTestsForEntityWithCompositeKey
    {
        Query query = QueryFactory<MyEntityWithCompositeKey>.Get(DbConfig.FromProviderName("Oracle").MappingConvention);

        [Test]
        public async Task Insert()
        {
            var sql = query.Insert;
            await Assert.That(sql).IsEqualTo("INSERT INTO MY_ENTITY_WITH_COMPOSITE_KEY (PARENT, NAME, DESCRIPTION) VALUES (:Parent, :Name, :Description)");
        }
        [Test]
        public async Task Delete()
        {
            var sql = query.Delete;
            await Assert.That(sql).IsEqualTo("DELETE FROM MY_ENTITY_WITH_COMPOSITE_KEY WHERE PARENT = :Parent AND NAME = :Name");
        }
        [Test]
        public async Task Update()
        {
            var sql = query.Update;
            await Assert.That(sql).IsEqualTo("UPDATE MY_ENTITY_WITH_COMPOSITE_KEY SET DESCRIPTION = :Description WHERE PARENT = :Parent AND NAME = :Name");
        }
        [Test]
        public async Task Select()
        {
            var sql = query.Select;
            await Assert.That(sql).IsEqualTo("SELECT PARENT, NAME, DESCRIPTION FROM MY_ENTITY_WITH_COMPOSITE_KEY WHERE PARENT = :Parent AND NAME = :Name");
        }
        [Test]
        public async Task SelectAll()
        {
            var sql = query.SelectAll;
            await Assert.That(sql).IsEqualTo("SELECT PARENT, NAME, DESCRIPTION FROM MY_ENTITY_WITH_COMPOSITE_KEY");
        }
        [Test]
        public async Task Count()
        {
            var sql = query.Count;
            await Assert.That(sql).IsEqualTo("SELECT COUNT(*) FROM MY_ENTITY_WITH_COMPOSITE_KEY");
        }
    }

    public class QueryFactoryToKeyTests
    {
        record Person(int Id, string Name);
        class PersonAddress
        {
            [Key] public int PersonId { get; set; }
            [Key] public int AddressId { get; set; }
        }

        [Test]
        public async Task IntegerKeyValue()
        {
            var key = QueryFactory<Person>.ToKey(5);
            await Assert.That(key.values.Equals(new[] { ("Id", (object)5) })).IsTrue();
        }
        [Test]
        public async Task IntegerKeyPropertyValue()
        {
            var key = QueryFactory<Person>.ToKey(new { Id = 5 });
            await Assert.That(key.values.Equals(new[] { ("Id", (object)5) })).IsTrue();
        }
        [Test]
        public async Task CompositeKeyValue()
        {
            var key = QueryFactory<PersonAddress>.ToKey(new { PersonId = 5, AddressId = 6 });
            await Assert.That(key.values.Equals(new[] { ("PersonId", (object)5), ("AddressId", (object)6) })).IsTrue();
        }

    }

    public class ValueListTests()
    {
        ValueList<int?> list = [1, 2, null, 3];

        [Test]
        public async Task Equals_SameTypeAndValues_Succeeds()
        {
            ValueList<int?> other = [1, 2, null, 3];
            await Assert.That(list.Equals(other)).IsTrue();
        }

        [Test]
        public async Task Equals_SameTypeOtherValues_Fails()
        {
            ValueList<int?> other = [1, 2, null, 4];
            await Assert.That(list.Equals(other)).IsFalse();
        }

        [Test]
        public async Task Equals_SameUnderlyingTypeAndValues_Succeeds()
        {
            List<int?> other = [1, 2, null, 3];
            await Assert.That(list.Equals(other)).IsTrue();
        }

        [Test]
        public async Task Equals_SameUnderlyingTypeOtherValues_Fails()
        {
            List<int?> other = [1, 2, null, 4];
            await Assert.That(list.Equals(other)).IsFalse();
        }

        [Test]
        public async Task Equals_SameUnderlyingTypeDefinedAsObjectAndSameValues_Succeeds()
        {
            List<object?> other = [1, 2, null, 3];
            await Assert.That(list.Equals(other)).IsTrue();
        }

        [Test]
        public async Task Equals_SameUnderlyingTypeDefinedAsObjectAndOtherValues_Fails()
        {
            List<object?> other = [1, 2, null, 4];
            await Assert.That(list.Equals(other)).IsFalse();
        }
    }
}
