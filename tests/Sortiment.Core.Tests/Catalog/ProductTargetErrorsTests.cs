using Sortiment.Core.Catalog;
using Sortiment.Core.Products;

namespace Sortiment.Core.Tests.Catalog;

public sealed class ProductTargetErrorsTests
{
    [Fact]
    public void SkuTakenNamesTheSku()
    {
        var error = ProductTargetErrors.SkuTaken(Sku.Parse("TS-001"));

        error.Code.ShouldBe("product_target.sku_taken");
        error.Message.ShouldContain("'TS-001'");
        error.Context[ErrorContextKeys.Product].ShouldBe("TS-001");
    }

    [Fact]
    public void ModelCodeTakenNamesTheCode()
    {
        var error = ProductTargetErrors.ModelCodeTaken(ProductModelCode.Parse("linen_shirt"));

        error.Code.ShouldBe("product_target.model_code_taken");
        error.Context[ErrorContextKeys.ProductModel].ShouldBe("linen_shirt");
    }

    [Fact]
    public void ConflictsNameTheProductOrModel()
    {
        var product = ProductTargetErrors.Conflict(Sku.Parse("TS-001"));
        var model = ProductTargetErrors.Conflict(ProductModelCode.Parse("linen_shirt"));

        product.Code.ShouldBe("product_target.conflict");
        product.Context[ErrorContextKeys.Product].ShouldBe("TS-001");
        model.Code.ShouldBe("product_target.conflict");
        model.Context[ErrorContextKeys.ProductModel].ShouldBe("linen_shirt");
    }
}
