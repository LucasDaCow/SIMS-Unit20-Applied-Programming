using Microsoft.AspNetCore.Authorization;
using SIMS.Web.Controllers;
using System.Reflection;
using Xunit;

namespace SIMS.Tests.SecurityTests
{
    public class RbacAuthorizationTests
    {
        [Theory]
        [InlineData(typeof(AdminController))]
        [InlineData(typeof(AdminAnalyticsController))]
        [InlineData(typeof(UsersController))]
        [InlineData(typeof(RolesController))]
        [InlineData(typeof(CoursesController))]
        [InlineData(typeof(ClassesController))]
        [InlineData(typeof(EnrollmentsController))]
        public void AdminControllers_MustEnforceAdminRoleAuthorization(Type controllerType)
        {
            // Arrange & Act
            var authorizeAttr = controllerType.GetCustomAttribute<AuthorizeAttribute>();

            // Assert
            Assert.NotNull(authorizeAttr);
            Assert.Equal("Admin", authorizeAttr!.Roles);
        }
    }
}