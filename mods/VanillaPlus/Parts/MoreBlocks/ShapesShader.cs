namespace MoreBlocks
{
    /// <summary>
    /// Shapes.fx in compiled form (tools\compile-shaders.sh), with the header that XNA puts in front of an effect,
    /// packed with Deflate and written as Base64. Made from Shapes.fx; do not edit.
    /// </summary>
    static class ShapesShader
    {
        public const string Code =
            "1VptiJzVFb7vx8y887E7+5Vk82EcMKjRErZsEDUfuzGrRFjb1WRqsIFkm8yaLZPsdnej21bad4qUlNo6Vksb8ccsjWJn+yNQS1MIJi0ppBDpigH94Y9pO9QIIvkRgoLN9Jxzz/2Yd8ds" +
            "aLSQgZc959xz7z33uefee+65+/f0pVO9QohZV4ivC/Nzko2rC22S9uCDYrHPKvf5u9FfHL7HJ6aKB6x+zn0J/cTg+8Z44Wl7PH3OF99PGr6RqYlvF/bPjE8cln1hNwetvpTM/qUUDg+M" +
            "ThcsncoS9TLwPfjdwsjE9Dh1qHTeW6JeEr6dRw4Pjz95cMbW6XCvXQ/Ht2tiav9Brql0drhL9/fQxJPbJ4oTU7ZOeB39bTv0rfHC4Rkw1+icdJfGBSrsnCzsP1IcndI6l5aol4WPhjY0" +
            "PmXPIf7Wedb6sOqijY+PzhSmhgtPFYpGf9dS+kOFyZmDxo7nvGvb1iXnmqpunzg8PTN6eGba0j2/RP0O+B4oFCee5hZwKjx7AbSwNQHfY4XieGFMriFUWxfR7YFvaHxs7Mh0YVtx8uDo" +
            "rsLszJGpgtbfZem7PI6vTUwdGi3i9Cht0/6zfvM4UP+RwsxokSZmsf4bfvM6Xo7645OPjE6q6V9c56LfvDcs03V4JKaKrrMm1rxvtaPfF5ptSrHuvrjRTVht2D/X+uyfwn+pcrFEuXeD" +
            "5TiE4yzYAQMYgq/K/D6g98D3W+ZDoJ+Bb575CtCvwPcq82eAPgXfa8zXgH4/tth3do4emiwWpjSOryeMXcGXhKP7f8SxDMxzcYPj60AfjxsczwF9Nm5wvAh0PW5wDAAPP2FwvBPodYlW" +
            "Pq+QND55OWjej292LN+Hcb+XMFheBvpSwmDZA+PtCAyWG4HuCwyWu4AeCQyWM0BPBi32AgOlxnIw1Xx23+zr+05wiHVJg+Ug0JuTBst9QO9JGixDoJ9JGiwrQL+SNFieAfpUMrrXL/bJ" +
            "o+nms/5mx3ESBlZMGRyPAv1syuD4OtDHUwbHc0CfTRkcLwJdTxkcAwDFT0fPwMU4LmSaY5+bfW2fhDG/kTY4LgB9Pm1wvAT0R2mDYwcMOpMxOPYB/ZWMwXEE6OGMfWYbDFWsFLQ1Y+VE" +
            "4vMdheIBFTCrOoNt1465UJafFKKN46/onLRzzOm3uBeNFEfHD3N5q7odn1M3SWcqhof7Cyr+2HlwdLIAweJathF9pJPr5qy6RVyTFn8BY2aLH4TKe6xBzgL9ksWfAPq8xV8E2rcmPAf0" +
            "ZovfDfSMxZeB/p3FnwO6bvE+AJqz4tyNQI9Y/AGgQ4s/DvQZi68B/ZnFZwCAnAXgZqBHLL4IdGjxrwB9wuIXgK7b8ScsvF4rTuwD+jOLn4WJHbJimrNAl61zuQMm7/2khQ843jprj6wA" +
            "XbTWeh1pywd7gd5o8WfbjD/PWvQvuHwYZDvge1HhB/Q++N5ooXsUZM9auhWgX2mTvppin1Xxsn2l8Kw1JSJrBOkG/JRsgSo0GlcbK8T2XdseWAPsbSzTlUKRQ/nk9N7+vX1wVO+fmpie" +
            "GJvJ3fnY+tyO4Z3DOfD2A4Wp3PaJQ5PjsMZz92zo33DfPX19G756T/+9G8X8/PyjZGa2As0McKP091YwM4Y9CA9dEUx3QhwqrOJyNw3BDfna6okA6XwJeQfLAtItSzoD9EsVZbUapxrC" +
            "SwiGdxXGOaLHmXCkjO4aPE6sWCTsAsJzltfnOZL5TbK3GGNb9g7JMtR/jdeylZ+Y92AY2Iojvpgf5VhkQsekMwBvB/qRX+vfUzc4l200l+GA3aaZy2xZ0g7Mk6SFlNeUDthWk/OdCDOi" +
            "Dm3V5TyKIGyT4Y3nkC/U8WPeJd7RvE+8q/mAeI95Qf3XYTtRvEt8TPM+8XHNB8QnTP0atheY+sQnTX3iU1Z/yKeB57HUlK861Jai3ZojGmVrhTWtyV09ak3+yqxJV8rSlq+uAdkn5G9y" +
            "nn2MweFb56iz0RX3cqM7yCC3Se9R0ouDbJXYx3qTJEO9lDjKsl+TDEYAuidYdoZkKG0XF1hWpz5i1MdH3MdnjjnbVb8xV64lW9ZJMqdJZuWhlvTnVndan9aho+vofFhzQDIf1Wt5FwG/" +
            "b60Xvf8t1lscjy/W4ZzPvEJayXXO0E6uWQnBG92T43JPfhD7WvHHt0/i/ozyBMhnX75wBtOB4GzwLWxDeQDyt86f3wKRySCUbXr52LE3UZ4EeT6fB1n5z5j2gm8rylOy/U1yrwihPDyN" +
            "8jTIU+/+ZvNHj86eVucByjNyX3nzvp//a8tPjh7douRyv6kNvnxs5Zsi/OEA/KV22qX+lu/3bBjo739xYGzsx6SfBTnoYJ8Db50f3rrn+R+RvAPk/f3ToPfvrVt+1gdlGZJ3gvwf3+sZ" +
            "2PP8X7bOV6uboA6130XtVwbHxm6HtnKD/f2/p3F1y3HdjyEajglWxCDKe0C+qXpy4Jffuaj3xj559l3KRXwW5bA/XvJbyF2QBxH5tfbXGOxtrqY92AMTTPuw/yXUHlwWQbaiaMeiXYv2" +
            "LDoO9DeJ9nBvK8doayEa9k1ReYKOP71Pgyxf2UP6ceAXWD8e0cd9/EP6UD+t93ocWz7MUn0cG6W5VEwAuo2Kq/dx5KuV3br/POlAeKd1kA9Efs60n6f+IHbyXNrrRdgNbao4wxWNkqmb" +
            "Rz5s1zFIHtqSZwacN2X8ElSGZ1CVywI8e8qeLsPzqEGxC/afIPsbL8SI76T+A/nkAGdCF9mLZZ7Igu6rdCaibT7wHp1zssyTZ1rJp60yQzzYWcFPydBeqDsnzzszpm7W8ax6KEeMfKpH" +
            "9ocSIw9s/Bj6+pjOLdizCb+9VJZFHEI3qGu8Eb8UlMeoPEFjRyx8CtMThBtihfXWQYU4yGI0FmXzEOCWr3hiqIRtxKgN0i+vh1sN2FDC/n2ac5yHalli36jEyb4A2quGu7lc1m1g6oR8" +
            "zKX5ENoHEsBjOfgI+QCWJ9gHXC5LsA8oXmLnEw1tzJnxqraq1FcA2Pk0Z6QH2OKaRFvlPEqe5pHmJ8H6SRgLYp2wsPbJH2D9BDKu8EQvjVPagj6HY8xDDFKtSH9xUFaS/iLLfRo31pV8" +
            "jNrVa6wi+ThhFhMLJcXL65i0MSCbsa0PyR8CmDOH4jG5DnwoQzoJ7SIuDu0/AdG3UwhQv7SebqdVnBOyH9vwxUvULmLTTfUzRCOOKegzCf6ncEyS31aBHiIcJT+EMZnGEfURx71U32CH" +
            "+nE5/lJS3SHA7hTbjbYqOY4B9pvwbnCYO+BDu5OEldRFbALxCeuivUMsDwhD1Z7H+nFuG3EAzC7F2PYk7YtyX0tBn4gh8CX04RThKAg/sJH8HvtNQr8gL/mMV4rmSeKVhvGnYH4UXliG" +
            "eKXFQuhqfgFjVo0X6iu80hZecg0GNOY49x9nPiX3Yz3mNNB3yDjPVXMaxdHl/RNxSMOY7HWapnUjcfCoPdoXX1A6HtmQr4gmv8f13yihbiu99RRpVrH9kq/LqQ7cOQTtGYLWbfOeIWh8" +
            "1YrcNzO8jwyFivfpnFL7Mc1rSfm7T+NVtKt93+U599lGH/ZcyQdAV8Eeua8FdLZ+TH4QwN9uwtPT60H5mprfgPcVuUYUT3cWPb8B7yut1oOv7Zd7m0/rmOyZ87UsIHszojqXgXbUOGR5" +
            "leyKkY4gXrbrUh0blxj7iJyLHtJvo7RGviLXsktzhXXuYl9KMoboP/KcNnuDJ88r2nNTdKbKM60NeFPf0/Vj+s4nYE9X50gv+WM7jK2dfdzyA2tepR3KT6CtOZ9iDumP8qyXfIoxwjMf" +
            "9mXsr2x0GhjfVLJ8biiZwzkOj89cj+dPnRPqXMAzWp0LEKND35dDwXMZ0Nw2YPyNCgTsDvLy3JTzsJd1cK/woM5der1mqc27eZ8DfTpnuykuiYE9VziGQbpe8sQFXoNo60WyLaljMxmr" +
            "IQZpfSc3Z26S4q4GzXs3x3lJHXfJukkdd0le9SUoXhNzno5pHCXjuIfsI3sE7THSR3zam5/l80Pi6XFMk7TOWYytcD92AJsu8vtsiNip9WTruKyThBhF6ST4LEyALMm0wvtu9nuH12M3" +
            "4VvV8bM8R+vkb1HcEjoebtAZLvMegmIoj/qvc/zZSXbEeW9yOL6KcbzlW7oO6/qa7+JYTNXFGDuv4zmH1k2ePsNX6YsZfeLlOCXfAfU7eF05tHarYZcYAuzqGK+6qp2cFZObNh1qA/e6" +
            "nBW/OTre7iSb1XjZHyybXb5TCG4P/fWD0In4D/bh63uE0DbbOi7HTGoe5N1C9uExxq6FU4e2oYfs7YC5lhjI8XaCz3aCjpoXwL0c8LyreZH6cr1koX5W770JkmGeS8XWPvlP/oUOHctp" +
            "WVnu4VSnHLNizhjJqpRPUzoxqlMtG7/w+e5R59xVrzU/au9qWHeMKu2D6g4gsZLtu2yTvFupOZD4dDfhXdVzJsvzVrmv4quwma9ad9MP4LvI5e3UnyPKvLeTDRXpF5+yTgLvEHSWKJ0E" +
            "j1loO3thzqp4f6O7nbxPqvVo31UlJkJjIvlObb/08Wh5j7y/Nd0Zmdb+bHTleenQ/ahechlfESR4PuqcJ8U0toy/o7lG/f6TVHnxKZ1rfJ7z4oGVa8Rc4CmK4dooN4X58PfwvYlkWZJd" +
            "ZplPHbc36XU7Jqeec+T/Ak6SrKNJb9oxeXalN+uYPLuS/cAxeXZV1/6/vKXyheZtUeXKXa0b+X80O33/hefv85OtU/g3kp+/2nhCjDz24E7H3f3Q1cbtel734nkPMkfNa0nk9sh8k87R" +
            "bsbx23nH63hLmJn9X+3MgJ07H+6MvE/ZdGdEdrXRJbYPP7wruD54B/v73+E8XA3/Vo4d+9uAaSsrHto9vJ3fykfcyLuZssG33teG8E0Hfln44SoyOUJaKKfnq9WtqXdv22xyhCHnNwcH" +
            "S2G4SeUIrTewAZUr7ZXybaZ3mftcZXKop1UJyldz7lPmZ69uhb/U/hopp/7+8MgH9z/8pyv3o/wWkB+f3HIac54n18YG9t/xFOUs18r2z6CNY2OvDaj2V5K8sdV+50H5rZQDHh6Iypc1" +
            "vQmFup3li96KZA54RRM+8u/15jgXvycp2kGdmtL3NI35lURN5UTh7Kup96YuuOtE36Ju9P1JtYf7cxuXu5H3JTfyPuVG3qfcRe9TTs2NvEe5kfcot+k9KiAe36NUftLlc83OT3JeqGZy" +
            "lXQHKffoO7A8s3o4V6rOPpdt5vtLSZ7xiH8+7KXcY7Vs4vIL5ZWUm71g3yXCVRyv4Hsg3iV69D0CbRVNNmA/q/neYNtg4hBRMjEW6tK86rsXnt1d0F5Xy3EEkXHIHB/E6HNYT43DhbvQ" +
            "amgjcicCmbrzZWp411it7zcBx7AmnsUzPWOd75yPsGLofEnZzPqE/wZ5Dzih9BUma/T9R57/y8V/KsvFXysyZ+uFGGvHOP5yxds/7cot4Ho/EdB9RvqU4HjPo7dJzWOus7Ysd4X0lY7P" +
            "ddrZr2LMdzDvcxumXPId8l2UYrJlubq2wad31CuWvuQ7pN2gn4X4dwj84lhZxqDtMOa6NWbMw30a3qL15fuEiRnRnz+0YrkewvMWfd+XObu1gONaHWupHEA1bObtuE3G8Ywz2PxP3T7q" +
            "reWYX9WFvWfuVp0vxjFWOTal/HIN7pMUp2F8tjpyBrX632fUWxXR+7z/3UbdlS10W/1fOOr2RnSv9f/aqL8ion+t/wlH/eXi+v6n/b8=";
    }
}
