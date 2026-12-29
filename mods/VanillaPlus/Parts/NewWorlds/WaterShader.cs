namespace NewWorlds
{
    /// <summary>
    /// Water.fx in compiled form (tools\compile-shaders.sh), with the header that XNA puts in front of an effect,
    /// packed with Deflate and written as Base64. Made from Water.fx; do not edit.
    /// </summary>
    static class WaterShader
    {
        public const string Code =
            "7VldaFzXET7n/uxeSWvtSk6pKSHeFjU0JBi1MsbB0U8s/wU2oOinmNbgKNbKUiN7FUX+SeqHu6nUqATimyaFuoSwIm7rrIJJ6YseUiuEtPhBISkY4tI8qO1CFVyMHtKWQqvbmTnn3Hvu" +
            "ate7rmzoQxYOmpkzM/fcOXNmvnP1UdPau2nG2DYYJowUDIOFP97gr3sxQZty7klt3pJjs78kjG+PZ8/0TeW+lz02PZ47KZ7HYbyu6SkZK1vD/ueywdxyDX18ncHcwKmT+jy/tU0DDLDo" +
            "zU3kpnSd3fXZZcaPj03rOpM17JpojVPHxqSl0rlUx/MO5I5H1om/65oi1+xsjN3I8ayuaxmVdaXvgWPDExH9nUZ134PjJyK6T1bRjcN4fHxqClet3us1o47YPv3chj352IjmBq+Qb7i2" +
            "Q8PPZxWNep+Xra0VRn92dELk42D27PSpqaym32aG+mjajPrjk5MT2VC3UeqOWdF3sSucG0Mb+k/FqdY8qzFvbnIez81FKegD5QyMouTHgB6B8Zbk54CegbEg+UtAX4Txc8lfBfoDGL+Q" +
            "/CrQJbM85gPDJyCaU1oc37Gje3s34lhrnm9yXo/jT2Hxr1lhHN8B+m0rjOPHQC9bYRzXgP6bFcYxBQFI2GEc24F+yNZzMYyhLeu7VaEeJqvEsU/OP/pU7nRWntNKPpw6fOzNTuTOyHNb" +
            "yUdjHT6GTo7Qu7TIfG2SA23Smg0WW0/jMd7vafx1PO8an4LYPaQVikNAj2i8C/TrGr8I9DWNL/Hoht8DdLvG9wB9ROMngJ7T+ItAv6fxnwK9pvEJeNm0Vm92A21pgXKBzmhn4992mHOf" +
            "22Ecfyznr4LsAxivSn4F6E9h9MRCu92xjXYJkDmx0K4N6DSMGc3uXAW7PpBlNLsxoEdiQsfRQqfXMfz58FOyAgpN31/372e9g4/uvRfYo0zIUOdeCgRLH4Y/7dIHvQfup6r3CwsLHDKH" +
            "Q8bwKlhk8tmjHUfboR0dm8o9mxudTn+j/4H0ocxAJj0wNgzpl+7NnZgchzOV3rWjY8fDu9rbd3xzV8funeh73T/A+vr3D3Dj8IF1/+vBOr+LawFZsM785tc5ffZ/XWMC1jjwGC+rTZXq" +
            "mPqt+wbrzTw2KOgEO3A40yt1UvqemWW4cA1+Sfj5PmNPQAkyWLIwe+Oznt5nftTp7V/ag7ooN0H+ws2BvcAu5V2X5NvBpY07yri3Xbh3Wcr0ONHcxSNu0WNMpF0QFliq5H2HZDhfAtln" +
            "kDZ+YWto49q0TEEDEZkzInNDBfEsC+higZ7lxGkOKjb6F/OOg+WhgO+o562K3bvUXNchb/cG+fAREzJDy9ur8GcfxVHsOeYC5siYjC3G8yyMOYl3RX6YVfOjDE8vmKBr3SKfbvd3ehPn" +
            "BPfchj2HF+/WfQb7zJKeRq+oXOCMr4g9x30oQYn3IQfkPjAH97bQIPZwBfcf90jwBvE84K0VkR+Kd4g3pS9O9r6Hu8gr1KJDtqpF3wr29LysRfqezgV7am7YU5Rw6Gpnpc969jTa0xcW" +
            "LJYgL/yO1K4zm65dhPfBl3q7u1W7WNkdr7yOmZHa9RWqXYk68/rBF3+IOdnjvH0O/648/pS3hPBh+tU54p9YfAP/pmdvzC+V22LcsDYKLN1XMMr6mVqjpdVJVkM3VlZTb6XraLpOhfpr" +
            "wZn7bbq9E+vs2i9/19nR0dGtzmL/4htdHR2/7mr85M1H8FyiPAby8+///ZHLB4e7Hjhyvmv77NMkj4P8+/dc7upfvA9iUOhRddwBeWfjJ12XD361+77ZB7uvv7l2JazjcU/QBpzDuDrf" +
            "HneS8vzaLp7lsKaveuL8lwrQGEzOklTTuVMqiDpt4nkGmyFpk4D5Ng9rM2f7NJubmk0C5zQbk+Yt6BGiPtDZpzoS+pzBngO14vZ82sCLGoM2caotwL/iiPpDa8cRlz0G1x2TdQxpW9qJ" +
            "98H3RN+o58NcsWDDmmOarS39Ig0+C4K3Za+65ooYGy7atQFhiBrqOrLnwTPyhlyv6oFxeAfhp0XyRVkfk2Cn9irpCohcgvWXpL7wDTKPeOqbvqtijD0T+fL6qnK5z1A9MxPUoX/Knmlq" +
            "9XVN1lPVM0ck9p8hmR2Rndf6aAHvkvq3mQBvVa+92veY8tb6f9dbY3X0VtFPq/VZRXPIB0UbkMNxSZuQj3xF7bVNfXOI8JjJvrwie7LHgrxN0tmMsR7I2S9Rz+USo6kezcG/3qM55XLY" +
            "ozmdi7BH43q5zCdDo3HtiA2QxjXiOsLMivbxiSbVx3NBnv2AC1mDlmfn8C6u5dQ1vPPJOyQkc0T2H5I1iHrMhWwbLbgxItvO1Tcrg+2UC9rHQ1wwKGUjZNsUecYJksUjstMki0Vk9WCK" +
            "4Hth8HFvY/+W3+Y2fppZ2IhBamGU4Jtd8EFVfI3dHHa5pGGX9mAvX5TYxdCwy0yAyUTtycA4grlAMrHOaSmjb6N14JlquOdO4hy7As6xI9jja4RzUneoBt0mDnI7G/9K9Wb2xu+71/1e" +
            "wkGxCnjFqoJXWA3dxho4SNdNlOEgfgvM1KzpJmroJrXv1ULWnuJlMuUrVQF/Jargry0gf/jlv3QqDIbYCuXNIFd47NCfnu9GHIbypMBfv7lw4cKVl98/deXD5WXykwI50J2IwX524Q/d" +
            "Cse1UD94offkH3f19B781ZXR0VGSt4Ic1tAFGK9zoVjc8+FyZgnlW0G+p7jY/ZNnVrvFp7OenhDHqf6BmKEpwHRGgO9MqNHBnd1jgO90rKfu31uoDfvyPt8iMQTW77ibDLBFPMAWKXYt" +
            "gi2gL1C/QX2kWwSGywu7bYgvvBQrzqdAbgf9w4fnyru85FthHa0BdovDs3x6no7dbA27oR8duwnepz5nUEyGiIfnzONzDdYsfXoutBvTJB32EmfFlwzZB03xLWJerLMF59Ef4TtOeNl3" +
            "BW3BmoruYXpvpDE2RbdF4jROuLJI767zLfDOzdIeeSOcyzeDbROtkytbNxpnsS8mYMmE3BcucbFJ+SBwMdwtQC/ExahjAS5OyNiahIv/DDaEZ8nGBBtTw/Qm5U4psEEfJvnwC6q/mxCP" +
            "LRGfq+BziHDC7fjcQlhW4ROH9g1iVGgOYmmQrEFiac5aiW8FuxCnq1ip3BK5ZhLuxj3/R7Bm9NtGmITuAhLfJ3Bd83B/8JRPTt80xDpFHvp51FHva7FV8IXxuOni+9oy7ky+ry3yFfH5" +
            "PD47BrzC6jjXSO9DWN3V44X24hlxyNNSAV7qFbXOWCjzlA76MaUfcYfYBnvwL7zDyTsExSTfrOWmuAP4rp6bPLi7ODJmRVc/n80id+GMMivGxD3ClOezldbiUI42033LD+4zsJa8VXaf" +
            "kZ/K6Zxb5IPlUc8J7jjiDpMO1svg7LCg7nC6W0XvOGbwHVLwSbqXlWQ9ELE3xd0nr95T1IghWT9EnsU0Wo9Hq8wpZVeec1spZ8N8rBT7UHco2GOhWwruZDbooL6wp5zI2/I9xLoY2BcL" +
            "W4N6SnWMRpQfEjF2ksRLzO6WY/Av7npf3PXu1l0P8ytVAeeV/38e9ZKsvv/7/xc=";
    }
}
