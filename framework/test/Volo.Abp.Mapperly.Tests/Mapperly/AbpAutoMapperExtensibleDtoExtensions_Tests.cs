using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.Data;
using Volo.Abp.Mapperly;
using Volo.Abp.ObjectExtending.TestObjects;
using Volo.Abp.Testing;
using Xunit;

namespace Mapperly;

public class AbpAutoMapperExtensibleDtoExtensions_Tests : AbpIntegratedTest<MapperlyTestModule>
{
    private readonly Volo.Abp.ObjectMapping.IObjectMapper _objectMapper;

    public AbpAutoMapperExtensibleDtoExtensions_Tests()
    {
        _objectMapper = ServiceProvider.GetRequiredService<Volo.Abp.ObjectMapping.IObjectMapper>();
    }

    [Fact]
    public void MapExtraPropertiesTo_Should_Only_Map_Defined_Properties_By_Default()
    {
        var person = new ExtensibleTestPerson()
            .SetProperty("Name", "John")
            .SetProperty("Age", 42)
            .SetProperty("ChildCount", 2)
            .SetProperty("Sex", "male")
            .SetProperty("CityName", "Adana");

        var personDto = new ExtensibleTestPersonDto()
            .SetProperty("ExistingDtoProperty", "existing-value");

        _objectMapper.Map(person, personDto);

        personDto.GetProperty<string>("Name").ShouldBe("John"); //Defined in both classes
        personDto.GetProperty<string>("ExistingDtoProperty").ShouldBe("existing-value"); //Should not clear existing values
        personDto.GetProperty<int>("ChildCount").ShouldBe(0); //Not defined in the source, but was set to the default value by ExtensibleTestPersonDto constructor
        personDto.GetProperty("CityName").ShouldBeNull(); //Ignored, but was set to the default value by ExtensibleTestPersonDto constructor
        personDto.HasProperty("Age").ShouldBeFalse(); //Not defined on the destination
        personDto.HasProperty("Sex").ShouldBeFalse(); //Not defined in both classes
    }

    [Fact]
    public void MapExtraPropertiesTo_Should_Only_Map_Defined_Properties_By_Default_With_Single_Parameter_Map()
    {
        var person = new ExtensibleTestPerson()
            .SetProperty("Name", "John")
            .SetProperty("Age", 42)
            .SetProperty("ChildCount", 2)
            .SetProperty("Sex", "male")
            .SetProperty("CityName", "Adana");

        var personDto = _objectMapper.Map<ExtensibleTestPerson, ExtensibleTestPersonDto>(person);

        personDto.GetProperty<string>("Name").ShouldBe("John"); //Defined in both classes
        personDto.HasProperty("ChildCount").ShouldBeTrue(); //Not defined in the source, but was set to the default value by ExtensibleTestPersonDto constructor
        personDto.GetProperty<int>("ChildCount").ShouldBe(0);
        personDto.HasProperty("CityName").ShouldBeTrue(); //Ignored, but was set to the default value by ExtensibleTestPersonDto constructor
        personDto.GetProperty("CityName").ShouldBeNull();
        personDto.HasProperty("Age").ShouldBeFalse(); //Not defined on the destination
        personDto.HasProperty("Sex").ShouldBeFalse(); //Not defined in both classes
    }

    [Fact]
    public void MapExtraProperties_Also_Should_Map_To_RegularProperties()
    {
        var person = new ExtensibleTestPerson()
            .SetProperty("Name", "John")
            .SetProperty("Age", 42);

        var personDto = new ExtensibleTestPersonWithRegularPropertiesDto()
            .SetProperty("IsActive", true);

        _objectMapper.Map(person, personDto);

        //Defined in both classes
        personDto.HasProperty("Name").ShouldBe(false);
        personDto.Name.ShouldBe("John");

        //Defined in both classes
        personDto.HasProperty("Age").ShouldBe(false);
        personDto.Age.ShouldBe(42);

        //Should not clear existing values
        personDto.HasProperty("IsActive").ShouldBe(false);
        personDto.IsActive.ShouldBe(true);
    }

    [Fact]
    public void MapExtraProperties_Also_Should_Map_To_RegularProperties_With_Single_Parameter_Map()
    {
        var person = new ExtensibleTestPerson()
            .SetProperty("Name", "John")
            .SetProperty("Age", 42);

        var personDto = _objectMapper.Map<ExtensibleTestPerson, ExtensibleTestPersonWithRegularPropertiesDto>(person);

        personDto.HasProperty("Name").ShouldBe(false);
        personDto.Name.ShouldBe("John");

        personDto.HasProperty("Age").ShouldBe(false);
        personDto.Age.ShouldBe(42);
    }

    [Fact(Skip = "Mapperly requires IHasExtraProperties.ExtraPropertyDictionary to be marked as nullable")]
    public void MapExtraPropertiesTo_Should_Ignored_If_ExtraProperties_Is_Null()
    {
        var person = new ExtensibleTestPerson();
        person.SetExtraPropertiesAsNull();

        var personDto = new ExtensibleTestPersonDto();
        personDto.SetExtraPropertiesAsNull();

        Should.NotThrow(() => _objectMapper.Map(person, personDto));

        person.ExtraProperties.ShouldBe(null);
        personDto.ExtraProperties.ShouldBeEmpty();
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MapExtraProperties_Should_Map_Attributed_Regular_Property(
        bool createNewDestination)
    {
        // Arrange
        var source = new ExtensibleTestPerson()
            .SetProperty("Name", "John");

        AttributedMapperlyTestDto destination;

        // Act
        if (createNewDestination)
        {
            destination = _objectMapper.Map<
                ExtensibleTestPerson,
                AttributedMapperlyTestDto>(source);
        }
        else
        {
            destination = new AttributedMapperlyTestDto();

            _objectMapper.Map(source, destination);
        }

        // Assert
        destination.DisplayName.ShouldBe("John");
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MapExtraProperties_Should_Map_To_NonExtensible_Dto(
        bool createNewDestination)
    {
        var source = new ExtensibleTestPerson()
            .SetProperty("Name", "John");

        NormalMapperlyTestDto destination;

        if (createNewDestination)
        {
            destination = _objectMapper.Map<
                ExtensibleTestPerson,
                NormalMapperlyTestDto>(source);
        }
        else
        {
            destination = new NormalMapperlyTestDto();
            _objectMapper.Map(source, destination);
        }

        destination.DisplayName.ShouldBe("John");
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MapExtraProperties_Should_Map_From_NonExtensible_Dto(
        bool createNewDestination)
    {
        var source = new NormalMapperlyTestDto
        {
            DisplayName = "Alice"
        };

        ExtensibleTestPerson destination;

        if (createNewDestination)
        {
            destination = _objectMapper.Map<
                NormalMapperlyTestDto,
                ExtensibleTestPerson>(source);
        }
        else
        {
            destination = new ExtensibleTestPerson()
                .SetProperty("ExistingProperty", "existing-value");

            _objectMapper.Map(source, destination);

            destination.GetProperty<string>("ExistingProperty")
                .ShouldBe("existing-value");
        }

        destination.GetProperty<string>("Name")
            .ShouldBe("Alice");
    }
}
