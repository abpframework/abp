using System;
using Shouldly;
using Volo.Abp.ObjectMapping;
using Volo.Abp.Users;
using Volo.Blogging.Posts;
using Volo.Blogging.Users;
using Xunit;

namespace Volo.Blogging
{
    public class BlogUserDto_Tests : BloggingApplicationTestBase
    {
        [Fact]
        public void Should_Not_Map_The_Contact_Details_Of_A_Writer()
        {
            var user = new BlogUser(new UserData
            {
                Id = Guid.NewGuid(),
                UserName = "writer",
                Email = " Writer@Example.com ",
                EmailConfirmed = true,
                PhoneNumber = "+15550100",
                PhoneNumberConfirmed = true
            });

            var dto = GetRequiredService<IObjectMapper>().Map<BlogUser, BlogUserDto>(user);

            dto.UserName.ShouldBe("writer");
            dto.Email.ShouldBeNull();
            dto.EmailConfirmed.ShouldBeFalse();
            dto.PhoneNumber.ShouldBeNull();
            dto.PhoneNumberConfirmed.ShouldBeFalse();
            dto.EmailHash.ShouldBe(Md5("writer@example.com"));
        }

        private static string Md5(string value)
        {
            return Convert.ToHexString(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
        }
    }
}
