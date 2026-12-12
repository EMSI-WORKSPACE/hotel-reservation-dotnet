using Hotel.Core.Data;
using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Services;

{
    {

        if (!string.IsNullOrWhiteSpace(search))
        {
        }


        return await query
            .ToListAsync();
    }

    {

        await db.SaveChangesAsync();

    }
}