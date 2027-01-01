using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Shouldly;
using Volo.Abp.Data;
using Volo.Abp.Localization;
using Volo.Abp.ObjectExtending.TestObjects;
using Volo.Abp.Validation;
using Xunit;

namespace Volo.Abp.ObjectExtending;

public class HasExtraPropertiesObjectExtendingExtensions_Tests : AbpObjectExtendingTestBase
{
    private readonly ExtensibleTestPerson _person;
    private readonly ExtensibleTestPersonDto _personDto;

    public HasExtraPropertiesObjectExtendingExtensions_Tests()
    {
        _person = new ExtensibleTestPerson()
            .SetProperty("Name", "John")
            .SetProperty("Age", 42)
            .SetProperty("ChildCount", 2)
            .SetProperty("Sex", "male")
            .SetProperty("NoPairCheck", "test-value")
            .SetProperty("CityName", "Adana")
            .SetProperty("EnumProperty", (int)ExtensibleTestEnumProperty.Value1);

        _personDto = new ExtensibleTestPersonDto()
            .SetProperty("ExistingDtoProperty", "existing-value");
    }

    [Fact]
    public void MapExtraPropertiesTo_Should_Only_Map_Defined_Properties_By_Default()
    {
        _person.MapExtraPropertiesTo(_personDto);

        _personDto.GetProperty<string>("Name").ShouldBe("John"); //Defined in both classes
        _personDto.GetProperty<string>("CityName").ShouldBe("Adana"); //Defined in both classes
        _personDto.GetProperty<ExtensibleTestEnumProperty>("EnumProperty").ShouldBe(ExtensibleTestEnumProperty.Value1); //Defined in both classes
        _personDto.GetProperty<string>("NoPairCheck").ShouldBe("test-value"); //CheckPairDefinitionOnMapping = false
        _personDto.GetProperty<string>("ExistingDtoProperty").ShouldBe("existing-value"); //Should not clear existing values
        _personDto.HasProperty("Age").ShouldBeFalse(); //Not defined on the destination
        _personDto.GetProperty<int>("ChildCount").ShouldBe(0); //Not defined in the source, but was set to the default in the constructor
        _personDto.HasProperty("Sex").ShouldBeFalse(); //Not defined in both classes
    }

    [Fact]
    public void MapExtraPropertiesTo_Should_Ignore_Desired_Properties()
    {
        _person.MapExtraPropertiesTo(_personDto, ignoredProperties: new[] { "CityName" });

        _personDto.GetProperty<string>("Name").ShouldBe("John"); //Defined in both classes
        _personDto.GetProperty<ExtensibleTestEnumProperty>("EnumProperty").ShouldBe(ExtensibleTestEnumProperty.Value1); //Defined in both classes
        _personDto.GetProperty<string>("NoPairCheck").ShouldBe("test-value"); //CheckPairDefinitionOnMapping = false
        _personDto.GetProperty<string>("ExistingDtoProperty").ShouldBe("existing-value"); //Should not clear existing values
        _personDto.GetProperty<string>("CityName").ShouldBeNull(); //Ignored, but was set to the default in the constructor
        _personDto.HasProperty("Age").ShouldBeFalse(); //Not defined on the destination
        _personDto.GetProperty<int>("ChildCount").ShouldBe(0); //Not defined in the source, but was set to the default in the constructor
        _personDto.HasProperty("Sex").ShouldBeFalse(); //Not defined in both classes
    }

    [Fact]
    public void MapExtraPropertiesTo_Should_Only_Map_Source_Defined_Properties_If_Requested()
    {
        _person.MapExtraPropertiesTo(_personDto, MappingPropertyDefinitionChecks.Source);

        _personDto.GetProperty<string>("Name").ShouldBe("John"); //Defined in both classes
        _personDto.GetProperty<string>("CityName").ShouldBe("Adana"); //Defined in both classes
        _personDto.GetProperty<ExtensibleTestEnumProperty>("EnumProperty").ShouldBe(ExtensibleTestEnumProperty.Value1); //Defined in both classes
        _personDto.GetProperty<int>("Age").ShouldBe(42); //Defined in source
        _personDto.GetProperty<string>("ExistingDtoProperty").ShouldBe("existing-value"); //Should not clear existing values
        _personDto.GetProperty<int>("ChildCount").ShouldBe(0); //Not defined in the source, but was set to the default in the constructor
        _personDto.HasProperty("Sex").ShouldBeFalse(); //Not defined in both classes
    }

    [Fact]
    public void MapExtraPropertiesTo_Should_Only_Map_Destination_Defined_Properties_If_Requested()
    {
        _person.MapExtraPropertiesTo(_personDto, MappingPropertyDefinitionChecks.Destination);

        _personDto.GetProperty<string>("Name").ShouldBe("John"); //Defined in both classes
        _personDto.GetProperty<string>("CityName").ShouldBe("Adana"); //Defined in both classes
        _personDto.GetProperty<ExtensibleTestEnumProperty>("EnumProperty").ShouldBe(ExtensibleTestEnumProperty.Value1); //Defined in both classes
        _personDto.GetProperty<int>("ChildCount").ShouldBe(2); //Defined in destination
        _personDto.GetProperty<string>("ExistingDtoProperty").ShouldBe("existing-value"); //Should not clear existing values
        _personDto.HasProperty("Age").ShouldBeFalse(); //Not defined in destination
        _personDto.HasProperty("Sex").ShouldBeFalse(); //Not defined in both classes
    }

    [Fact]
    public void MapExtraPropertiesTo_Should_Copy_all_With_No_Property_Definition_Check()
    {
        _person.MapExtraPropertiesTo(_personDto, MappingPropertyDefinitionChecks.None);

        _personDto.GetProperty<string>("Name").ShouldBe("John");
        _personDto.GetProperty<string>("CityName").ShouldBe("Adana");
        _personDto.GetProperty<int>("Age").ShouldBe(42);
        _personDto.GetProperty<int>("ChildCount").ShouldBe(2);
        _personDto.GetProperty<string>("Sex").ShouldBe("male");
        _personDto.GetProperty<ExtensibleTestEnumProperty>("EnumProperty").ShouldBe(ExtensibleTestEnumProperty.Value1);
        _personDto.GetProperty<string>("ExistingDtoProperty").ShouldBe("existing-value"); //Should not clear existing values
    }

    [Fact]
    public void MapExtraPropertiesTo_Should_Validate_Properties()
    {
        using (CultureHelper.Use(CultureInfo.InvariantCulture))
        {
            ObjectExtensionManager.Instance
                .AddOrUpdateProperty<ExtensibleTestPersonDto, string>(
                    "Name",
                    options =>
                    {
                        options.Attributes.Add(new StringLengthAttribute(4));
                    });

            var person = new ExtensibleTestPerson().SetProperty("Name", "John");
            var personDto = new ExtensibleTestPersonDto();

            person.MapExtraPropertiesTo(personDto);

            person.SetProperty("Name", "John Bush");
            Assert.Throws<AbpValidationException>(() => person.MapExtraPropertiesTo(personDto)).ValidationErrors.ShouldContain(x => x.ErrorMessage == "The field Name must be a string with a maximum length of 4.");
        }

    }
    [Fact]
    public void MapExtraPropertiesTo_Should_Not_Overwrite_Regular_Properties_Without_OptIn()
    {
        var destination = new ExtensibleTestPersonWithRegularPropertiesDto
        {
            Name = "Original Name",
            Age = 25
        };
        _person.MapExtraPropertiesTo(destination,MappingPropertyDefinitionChecks.None);
        destination.Name.ShouldBe("Original Name");
        destination.Age.ShouldBe(25);
        destination.GetProperty<string>("Name").ShouldBe("John");
        destination.GetProperty<int>("Age").ShouldBe(42);
    }
    [Fact]
    public void MapExtraPropertiesTo_Should_Map_Regular_Properties_When_Enabled()
    {
        ObjectExtensionManager.Instance.AddOrUpdateProperty<OptInMappingTestPerson, string>("Name", options => options.AutoMapToNormalProperty = true);
        var source = new OptInMappingTestPerson().SetProperty("Name", "John");
        var destination = new ExtensibleTestPersonWithRegularPropertiesDto
        {
            Name = "Original Name"
        };
        source.MapExtraPropertiesTo(destination, MappingPropertyDefinitionChecks.Source);
        destination.Name.ShouldBe("John");
    }
    private sealed class OptInMappingTestPerson : ExtensibleObject
    {

    }
    [Theory]
    [InlineData(false, "John")]
    [InlineData(true, "Original Name")]
    public void MapExtraPropertiesTo_Should_Map_Unregistered_Regular_Property(
        bool ignoreName,
        string expectedName)
    {
        // Arrange
        ObjectExtensionManager.Instance
            .AddOrUpdateProperty<OptInMappingTestPerson, string>(
                "Name",
                options =>
                {
                    options.AutoMapToNormalProperty = true;
                });

        var source = new OptInMappingTestPerson()
            .SetProperty("Name", "John");

        var destination = new UnregisteredRegularPropertyTestDto
        {
            Name = "Original Name"
        };

        // Act
        source.MapExtraPropertiesTo(
            destination,
            ignoredProperties: ignoreName
                ? new[] { "Name" }
                : null
        );

        // Assert
        destination.Name.ShouldBe(expectedName);
        destination.HasProperty("Name").ShouldBeFalse();
    }

    private sealed class UnregisteredRegularPropertyTestDto
        : ExtensibleObject
    {
        public string Name { get; set; } = string.Empty;
    }
    [Fact]
    public void MapExtraPropertiesTo_Should_Map_Attributed_Properties()
    {
        // Arrange
        var destination = new AttributedTestPersonDto();

        // Act
        _person.MapExtraPropertiesTo(destination);

        // Assert
        destination.Name.ShouldBe("John");
        destination.Years.ShouldBe(42);
    }
    [Fact]
    public void MapExtraPropertiesTo_Should_Respect_Ignored_Attributed_Properties()
    {
        // Arrange
        var destination = new AttributedTestPersonDto
        {
            Years = 25
        };

        // Act
        _person.MapExtraPropertiesTo(
            destination,
            ignoredProperties: new[] { "Age" }
        );

        // Assert
        destination.Name.ShouldBe("John");
        destination.Years.ShouldBe(25);
    }
    private sealed class AttributedTestPersonDto : ExtensibleObject
    {
        [MapExtraProperty]
        public string Name { get; set; } = string.Empty;

        [MapExtraProperty("Age")]
        public int Years { get; set; }
    }
    private sealed class NormalTestPersonDto
    {
        public string Name { get; set; } = string.Empty;

        [MapExtraProperty("Age")]
        public int Years { get; set; }
    }
    [Fact]
    public void MapExtraPropertiesTo_Should_Map_To_NonExtensible_Object()
    {
        ObjectExtensionManager.Instance
            .AddOrUpdateProperty<OptInMappingTestPerson, string>(
                "Name",
                options =>
                {
                    options.AutoMapToNormalProperty = true;
                });

        var source = new OptInMappingTestPerson()
            .SetProperty("Name", "John");

        var destination = new NormalTestPersonDto();

        source.MapExtraPropertiesTo(destination);

        destination.Name.ShouldBe("John");
    }
    [Fact]
    public void MapExtraPropertiesTo_Should_Map_Attributed_NonExtensible_Object()
    {
        var destination = new NormalTestPersonDto();

        _person.MapExtraPropertiesTo(destination);

        destination.Years.ShouldBe(42);
        destination.Name.ShouldBe(string.Empty);
    }
    [Fact]
    public void MapExtraPropertiesTo_Should_Map_Normal_To_Extra_Property_When_Enabled()
    {
        ObjectExtensionManager.Instance
            .AddOrUpdateProperty<OptInMappingTestPerson, string>(
                "Name",
                options =>
                {
                    options.AutoMapToNormalProperty = true;
                });

        var source = new UnregisteredRegularPropertyTestDto
        {
            Name = "Alice"
        };

        var destination = new OptInMappingTestPerson();

        source.MapExtraPropertiesTo(destination);

        destination.GetProperty<string>("Name")
            .ShouldBe("Alice");
    }
    [Fact]
    public void MapExtraPropertiesTo_Should_Map_Attributed_Normal_To_Extra_Properties()
    {
        var source = new AttributedTestPersonDto
        {
            Name = "Alice",
            Years = 31
        };

        var destination = new ExtensibleTestPerson();

        source.MapExtraPropertiesTo(destination);

        destination.GetProperty<string>("Name")
            .ShouldBe("Alice");

        destination.GetProperty<int>("Age")
            .ShouldBe(31);
    }
    [Fact]
    public void MapExtraPropertiesTo_Should_Map_From_NonExtensible_Source()
    {
        ObjectExtensionManager.Instance
            .AddOrUpdateProperty<OptInMappingTestPerson, string>(
                "Name",
                options =>
                {
                    options.AutoMapToNormalProperty = true;
                });

        var source = new NormalTestPersonDto
        {
            Name = "Alice"
        };

        var destination = new OptInMappingTestPerson();

        source.MapExtraPropertiesTo(destination);

        destination.GetProperty<string>("Name")
            .ShouldBe("Alice");
    }
    [Fact]
    public void MapExtraPropertiesTo_Should_Map_Attributed_NonExtensible_Source()
    {
        var source = new NormalTestPersonDto
        {
            Name = "Alice",
            Years = 31
        };

        var destination = new ExtensibleTestPerson();

        source.MapExtraPropertiesTo(destination);

        destination.GetProperty<int>("Age")
            .ShouldBe(31);
    }
    [Fact]
    public void ReverseMapping_Should_Respect_Ignored_Properties()
    {
        var source = new AttributedTestPersonDto
        {
            Name = "Alice",
            Years = 31
        };

        var destination = new ExtensibleTestPerson()
            .SetProperty("Age", 25);

        source.MapExtraPropertiesTo(
            destination,
            ignoredProperties: new[] { "Age" }
        );

        destination.GetProperty<string>("Name").ShouldBe("Alice");
        destination.GetProperty<int>("Age").ShouldBe(25);
    }
    [Fact]
    public void Mapping_Should_Reject_Two_NonExtensible_Objects()
    {
        var source = new NormalTestPersonDto();
        var destination = new NormalTestPersonDto();

        Assert.Throws<System.ArgumentException>(
            () => source.MapExtraPropertiesTo(destination)
        );
    }
    [Fact]
    public void Mapping_Should_Skip_Incompatible_And_ReadOnly_Properties()
    {
        var destination = new EdgeCaseTestDto();

        _person.MapExtraPropertiesTo(destination);

        destination.IncompatibleName.ShouldBe(123);
        destination.ReadOnlyAge.ShouldBe(99);
        destination.PrivateSetAge.ShouldBe(25);
    }
    private sealed class EdgeCaseTestDto
    {
        [MapExtraProperty("Name")]
        public int IncompatibleName { get; set; } = 123;

        [MapExtraProperty("Age")]
        public int ReadOnlyAge => 99;

        [MapExtraProperty("Age")]
        public int PrivateSetAge { get; private set; } = 25;
    }
}
