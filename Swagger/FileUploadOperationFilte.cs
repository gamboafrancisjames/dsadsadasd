using Microsoft.AspNetCore.Http;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using System.Reflection;

namespace ApungLourdesWebApi.Swagger
{
    public class FileUploadOperationFilter : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            // Find any action parameter type that has an IFormFile property
            var hasIFormFile = context.MethodInfo.GetParameters()
                .Select(p => p.ParameterType)
                .Any(t => t == typeof(IFormFile) ||
                          t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                           .Any(prop => prop.PropertyType == typeof(IFormFile)));

            if (!hasIFormFile) return;

            operation.RequestBody = new OpenApiRequestBody
            {
                Content =
                {
                    ["multipart/form-data"] = new OpenApiMediaType
                    {
                        Schema = new OpenApiSchema
                        {
                            Type = "object",
                            Properties =
                            {
                                ["file"] = new OpenApiSchema
                                {
                                    Type = "string",
                                    Format = "binary"
                                }
                            },
                            Required = new HashSet<string> { "file" }
                        }
                    }
                }
            };
        }
    }
}
