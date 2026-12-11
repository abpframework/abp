using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;

namespace Volo.Blogging.Posts
{
    public class BlogUserDto : EntityDto<Guid>
    {
        public Guid? TenantId { get; set; }

        public string Name { get; set; }

        public string Surname { get; set; }
        
        public string UserName { get; set; }

        /// <summary>
        /// Not set, because the writers of posts and comments are visible to anonymous users. Use <see cref="EmailHash"/> for avatars.
        /// </summary>
        public string Email { get; set; }

        /// <summary>
        /// Not set, because the writers of posts and comments are visible to anonymous users.
        /// </summary>
        public bool EmailConfirmed { get; set; }

        /// <summary>
        /// Not set, because the writers of posts and comments are visible to anonymous users.
        /// </summary>
        public string PhoneNumber { get; set; }

        /// <summary>
        /// Not set, because the writers of posts and comments are visible to anonymous users.
        /// </summary>
        public bool PhoneNumberConfirmed { get; set; }

        /// <summary>
        /// The MD5 hash of the trimmed, lowercase email address, as used by Gravatar.
        /// </summary>
        public string EmailHash { get; set; }
        
        public string WebSite { get; set; }

        public string Twitter { get; set; }

        public string Github { get; set; }

        public string Linkedin { get; set; }

        public string Company { get; set; }

        public string JobTitle { get; set; }
        
        public string Biography { get; set; }
        
        public Dictionary<string, object> ExtraProperties { get; set; }
    }
}
