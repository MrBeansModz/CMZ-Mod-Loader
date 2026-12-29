namespace GlowAndReflections
{
    /// <summary>
    /// Air.fx in compiled form (tools\compile-shaders.sh), with the header that XNA puts in front of an effect,
    /// packed with Deflate and written as Base64. Made from Air.fx; do not edit.
    /// </summary>
    static class AirShader
    {
        public const string Code =
            "7Tx/aF3Xeef+eO/dJz29J9ny4qRpq9J0cbMsuHMIXvxDsq0YB9TWtfVWdTPYwpYsLbKlyfLiDsPe6wxrcSCva/5wtwyeqCnhOYyMBuYxNzGZYR1zmAeBeGtgGhNdwkLwH22XjuC379c5" +
            "97tX71lypMI2/Mh1zvnOd8495zvf73Ou/rHz1pURA78+eEJ4BuCJ4KnA0w3PVXg2IjwwZkLVHVzwbV1+Xr55ezHPZehpfHiOxM30qtCs/peB57cmx57V7/nRL+E9nfDsn53+3bGjc5PT" +
            "J/ldnrH/xOv0Uv064Pnq9OzUsd2jp8YUzuMK0U/1wz77RqfG90+eGZtSfWa85Lq8FvPMwXPw6OzYmJrjSyvol8V+J0an9Ptu3mGOhD81PaPXVPDvTAvsc2Dy+MScah9Ypg/CyjOKBsvg" +
            "IyvunZ59dnT2mGuv++3Xgfs6ODYzNzE8NnviFI+Jvxuqj6f6IEsfnJsdO3l8bsLOwSQKSfwC4k+MHhs7MHps8vQph7Y5aD/+3unjB0ZPHh/Ta5wI7rzuHPd76utjcfuLwUpodfzg5B+M" +
            "ufYbwfJ7ODg7Oa73MAzv3IdodvrkkGy9w9m+kn7PfH1Jv7lweZkbGj0xM5TitZfD5dc2PA0zVdt5M2y9T/iO4YnJo8+cHDt1SvRQaBWSwi+h3pg8Ond6dmx47Az+L8Z9NJPkS1S3g5On" +
            "5kZPHnXIFnckk5x7F8rS9OnjE27UeNxzmaS8F1FHTk+dPhFPweG+kknqUhx3z9T06WNq3A6rR7NJWmVa6FZc80UpvAMINzMJGhyEbZkam43HHMkmeXi5MTcD/qPZJK3soHbMl7NJHl9u" +
            "zHOAX8kqmrpZMiy0k1N8udyYN2G8t7Ka9vGgdszhXJJnlxvzUcDflFN7pObZKfyT7l8QHgxbyJaln11nq/7FNv2zVq9Je6u+3W36Op148MT0NKjRnjb917XpX7L9v3xS2MqY9W3G6G0z" +
            "Rsi6z2xo0+9X2vTrEJ3JMzfmvjb9N7bp38X91cyNub/NGA+0GQP55Iujs89g+RNt+j54B9rT+0F5nTx+ynyyTf9PtemP8vQlWDp0prZdk7PkOiKffhaeT0ufPtUHfYpvqvpNeH6q+QR5" +
            "WynjQSgfUfWzUL6g6q9C+YaqL3qiQC3tofy4qu+D8jFVPwvlC6r+CpSvq/oClD9S9W5QuI8qu4iu8CFVn4NyTdVfgvI1VX8Hyh+qei8QaLMi7BCUJ1T9HJTrqn4Zym+p+rtQ/kjVe4Eh" +
            "Nik9PgDlYVWfgnJF1S9A+WVVvwblW6q+EYR7UOnQKShfUPWrUH5f1XtBJw0oXfZOPpaVC7nYvv2JHQ9gE/B8x64XyhV4brbAfRlgLynca1C+Ck9vtBT3XYAvKlxk1o+gPtwCdxPAHopi" +
            "3AEob4fnQgvcKYBNKNxzUK7Ac6MF7kWA1RXuFShfhqc7vxR3EeALCvcjKH8Iz3AL3E0Aeyiv5gvl7fDUWuAeA9gRhXsWymfgudEC9yLA6gr3CpQv51nH3K/cmTDl5vrKPmmb0oSfhT1H" +
            "HZrN2837zJ7hXbsfFB2BMNepYvoQPnPq8JbDm80XJ4/OTp+aHp/r23Tg8337hg4O9ZGmn+3bM31iZhKMXd8Tj2157Def2Lz5sS88sWXr4+bSpUtfoWmW6kCN3TDSLhm438NpRiWIZBfr" +
            "9o12jlrXmOA2zPFhN8ejhmGe6FGc4yH02VX8sB3lNhGnXbrkAXU8wPDaxJC/v8o1erRG0w/P67g+w/rW52i9VMMyironZYEvxPBAyl4FZolqDrYzWED6wFODPQ49rtc8gME66kRDEwKs" +
            "UeNytOCZBsFxDPh/zVIzSu3/g77d/12Otv8g+x8o2l5DP5B4qxNo9xilGfB3RtH7HDwviC8UgBXzzG+YV+0epvzAkNo9tw8ungI6Gtojr+0eJfw/wE+PNbMGe/jm9aF+/U6E+7S3vKdv" +
            "Xr/+Q7Cgu+y+wZxrdt9gJnZva51RqW7LBShnaD9LsLf7Yaywdhjq8D7k/0pntFg/LO1YL0C9g+oRZnpwPys+4XtQb0K5Uc/yflN9hFRAVPFoPtjelPdtpDryAddzVMd3UD3KUdnxUhRB" +
            "33I9zTP35HHt5TGXksd9Th6fdLT9yxby2BB59IXvj6GPIzJoZfQFaz/UHlg8lU9Zdg+Wk13OMX18qYtlCzOVFdmn+m6EBwD/+aaz/c+/8bMfdrz9vdesLIZKFgF3wO6rlkUrfyHJBcqM" +
            "qfmUaioLDOWmjLB5lCWWjQBg75M9kn0kWYiozSM5wSdHbTQmy5CUrcyhTIcpGfdExlGmfcFHWeW5BCjbFRioHpj3RK4ZZ8TNv0z1EOZKfaIS8Fe5LuPUrS3FtaT5657srr3sZlOyO5O1" +
            "srvX0fbfRHZDRdt/kXjLyulZ5YtZu/mi9a3VHqAtRTv8lpJ7C1tORpezmZKPlj0N2+4p558/vqzfbn7N7D/w1EHPH9l7u/k5R6ffwTUCzPFg1fSNpHhwK/LfXcx17szH473bzQLM8eDT" +
            "firHo8vpHPXt5jqzZ+hpG8as4LfQ367ldrNk9o4M7eH37K9rPz5Uvr2v/H587y34leCH/Gl1Z6wjK6/d91f/tFXpTpCpgavYfuj5b/QjPEN+z/UdInOm4+3Pbkd4FuB7fu9bO2pPvb4N" +
            "4d/44CDp5hzAq5XKNj33zezn30rnJNrp5la+UbBC3yij6gHoXZZnn3QqtEF7mfQow8oIh3IIuA3BLUDfQZDzQZDvRmU9yXgAeB+QnxWXF6vsdxVIh/tmsMrtVK8GojdAdmHsMpVDVc7I" +
            "HLGchTED8x/1X6XtXLyF4+RAP2VNmcZBXZ+D+ebIFpTrAR+NBFlTRBzQ/fsIJwvryJrGc2wvygKLANasWBj3CwkGuBUeG9/VqCbHLsD7BqsZN04BcHCdi7TeMH4fjZUBWvO8A8LJES7X" +
            "c+RT8rpzTB+idSBtOabnPO5lRHvNe4v9A/KdTTUSmxiYHlzLedi7aih2NZRxYF+IH3JkZ2N+CIB2AaWKGzQG0j5H/FGGedm1EA0Ez1QeZl1O9jbr7HlJbDv7yB75BWw31hMf4doGxR8n" +
            "PqkirX6b+MojugENgf8adcb3LF8Gtgy0TLT5qg1oOM82Pkd14Ie65SH0z9F/T9uhezZ+7W18JmXjr4XWxg842v5dC//86h3iZWvjbb71gtoDJMYra2HPyU5fWtZGriZW/r9ky7072HLv" +
            "f5ktD1vYcomPKGc2ve6PnrRxENp4iI3IZqMdX60NFvlB/TXPMoNtBdRNCfuLOpvjFp/0pLU5rEd9ilVsHOSbzJI4yOprW/ed/PG7rD215VDw4pisIbbVJxxrT9nGsk3wXG6kUfGcjjAJ" +
            "25uBd2RIj7O+RTuVARtlwL7g+q0fELAtnLc2x1d2S2K5ak7slg92C+DnDdn0hrNTgaybbVDJ2k2xtTbP0yQYz81DGlL8+TDzDNEhq+gg+AHSAWyGw43jx4bkeEoSOy5W0rrtnt1Ye7sR" +
            "puxGX4e1Gz9wtP2O5Hp6FG2f8/kOUWCKQLsnKbDHX82LbUldYK/QJDqIxpfhnx95fB8IHIQE7F8JliPYuwL7kGD5BB5JLnCOhkUE60rA1hEsTMA2EqyQgH2GYAHBNvkM20ow390rQth+" +
            "gnUm+n6NYKXEnI8SrJjAmyRYJgGbos3EOT9B54gmfRZP9rIrYS+Xs7d8n8byddCWr+V+j7oeFKTz3HSXx95/iu/A8K0rd5eGk2pL5KidXXd3d+ILL3xNpjyTutuwdO2r8wGeVT7AZsfb" +
            "fyw+gK98AMxNDqrcBeqMQ5ILsbpkTmArpXc7/2G1/oJ+R6s8gJ+w8Q+Qv1Awa/Ujf2Jgy5Z/71/qTzxA/oTfwp+I2vgTfCaYxM0r3HAZ36N7SW6W4T2cR9gJD7Qt7ER9jPB1AL/UeAR9" +
            "kh3//K0/3/Gn372f4OsBPj7+/f7x8Z+8ZszVfuyL8F6Af3nrz3ekz1s2AHzLlh/g+LvGx8cTvs3Gu/Nt6l2qXHS5BopfXUxnOB9Q8V0e+IOqOyORNtDVErNRu+AWJL4frNpcLrb1gE9h" +
            "JOa0+dseydfqnHGPxIhxDtnFm84Hw3izG+LFw+RvxLlk64NhjNgNc+t2ue2Qch4Am+92ue2s5EpuiO+VE//AjlOkOYamBiamJmsrUp8swCJ39vQLenJL4lrfxaodLp4vkz8TSTv2Kxrr" +
            "+zG+R+9Ee7uOyj2wTnz6xLdC2AZYF/cJJZdTVu9sqDF8wTf1DXxFg2A4hw1kq8uVrJo32+6IaMv+VVzOSJnfU6RxO4k26JsWHR7mdLrBX9R+ZZZ8M0M5m4zLwzQq6ygvhfVI8imNiq1z" +
            "PqJJ68jR3vyC6pFhPzMCWE780Az5fDlsgzHZx8R8CuYriuKXZgS/Q+gdQj1D+GXCz4ufXIxsuwfjNaGdc2lYz0N9PdOR+CEE3xbL64XPEIfryMNMK1/emzeLde0vd8l7uL1cKQjfYd1j" +
            "fiI8C+uC9hzQxxcZDCkv1qyUhIb23aHQGOsB++BVW5fzFdcueaGK7t+LOoH2nuu+vAvHsbLDdeIdyU0Vqe6DnAQyv6z0z8oYWeiTJRlsOP8d8zkBrJVkK0Ie4Hek/cZ7Pvna++RByid/" +
            "0eVyhhxt/6vFec2tNTyvWVir85oV5nfcPfgW9ypWe0/CT50v6JzEm9eHdsCzE88cUme27tzB+gt47oBnDZy/GNgNbTvW4hxB37HQeQvmK9LPoCesbewVW2jvTIQ2b6DOitN5jsjeq6Bz" +
            "Bd+dK5DtrvEZMp8rJPPFfG7QKn8cnzvQmYPKg9hzBdQf/52wNRCL4Zkw4Y9QzhvtXYP6+C7Hn0Mc1PeE45M9Ms/Z83CGRaSvLMyO7fNdkwqPjbKJ74rH9jmHQjl6HqdAOtuH9eEaQ3kf" +
            "z6lJZzNsn/h8JSPrzlDuBfV/U3L5XDeS68+oHIov7UAD2MP35B0b6bwA9oTOMjKp+fNc0c6Wz8M75u2auZ3XwzbNd3O1tkWPY+0e52bYnvDesI3X+ZdQ/BIjtkH8O5fbRx4TmLp7Y+pp" +
            "nXXPHqy9PfBT9mDO2YMtcY5G7IGvczQSx1rdP2zvdCp6o704+/8pT7/Ced7L02M+/jTEvN/deeDya68j76fP4m3+/m5sXLvzcX0ezvqjGN/rk3jSnnfLfSen35fasPjMWt1PgrJPY7At" +
            "8glH59tDOQe2OjDdHpDus/oX3zHobKW1FSzTgzVrD32wC57EDxl1ZhDHxu85ve9BTOKJ3rdn2hIHnvfFJtm40J57Wz0fx59ldTZbdveyrJ63cQTHBmRvyRewfj3a7FDsmNDItVtb4Ms7" +
            "TOTi/EpaF93T82uv572Unj/kcvGHHW1J8AGWUbTdzhdpnd9fk/51E+fJX8K8s3zPbPPuNwS2YOK8u8X7iewV2vX38XuCldyvXOndLE4Zt8kZ0xfYl8BnghHaj3G3v9XZpfPKLn3B7cX5" +
            "Frnjb7rcsWmRO2ZanRHYiumlvvlNx0artWNB6vtobceCFOyXlD9uY+d+nexceBf54wK1x7g6Z6z7hfKdWjtcXc65/pu7vRTMjtXbwr7mSddg7vjIAIg4PH0DCO9w5+MosqiDKmR3O1O5" +
            "6/e/spVyzoWluWsav4vg9YHn3/jZ9sK3/3Yn5p0RXpS7cZcajR3N5h+62LUE8B+X/n7gx6Wnr37/zwa3dbz9vSs2Z44x7ZW/2bZzac6cbnq/AaujONjmzFl/4tWRGjxHrlr/oLDCGNjm" +
            "rYPU2X2PnN17S2Jgjkl7zAv1EecfNAm/R+ymjYN7SO01K59HF4dilobcgSuRvVzn4krO9XWYsN5h/kLiNMKp5h1OEXPQNKYvNjMU++i7+850Tw9x5mEu8zYnZ8iPaFRsDI/vzgNOaq6u" +
            "D38PUa6uS+A0ZT0NZ8+NxHuRi6fp/pvLpSNfdUKfTokrAzlbj1x+ICTfCnDmOyWnEMh8I/GpQPNibnue2/heF8azkeS5Q/GDuO7LHQZ7z5Hu6JGPZPMJxt0bsOcPi9WM5BfIJ5SzilDd" +
            "abR3GEN3VsH1QuKsgmlUoLMKuT8gNCq4s4rQ3S3gMTHHP0g+JeddGxUuo4/VdHgh5wPofMDOq1PyzfauRhee18C716f804zQj3PuzNfWb+1R9zpCievxvV0wXyMxeyBjdVHevim+GuYD" +
            "mpWi5JTjerkeqvxAEcYpyn09C9PtmJMuQZ/P0b3HwOY5Ar4H2sS9E3+yQPuKdMDzJIsT0hnLII2fI1/yA+FNbsvJnVNbR37mnDPjZtV9yKw6G+KcTpJ32c9qOt61eR/Nu5xDahLv8j3K" +
            "TpjrRbmXerEaSS4lY36qcvb87VHJNOZ9oW9MnybxdSB98LHnLT3uvKGXaJWh/IilXyi05vxTTPuG6I94z/D8K0dyxnX2G7l/QDzUEBlg3sD3Psy2Bv7rofZukAPMxz9i8/VAK8T7NVfP" +
            "At4Nd7eoR86A5BvGStrnvOfPr70/b9LfTHnWn3/I0farkrfRtN0vtA3ozswj9GeRzNK/e7Hm3xOaRJ58AHMC/bENdzSsdagY37SI8Tuc3S7J93uN+i5ik5LYAfouEO20nGf77jzZRHQn" +
            "r2pjeo5BhdYR2oveepq+7tv2wPLu046+/ym8q++8Lrpv0kLy3+y3Zq8q38/C/lrFS/aMRP3tpjWPUyj6if/I07L3SlYrQ+ynNndjaInnGfZbig4nW5Vd7MeancpPBVgTYORfblN+an9r" +
            "/6+kvjltJ4ulBcsbHezD1XRuqENsWoJXTMwr+u4C2gfs3+V8ryZ+2p6w3XnQnwgP5R488mke+DTv7rr7qbvu5Wr6/kCHu2NB/t35rjifY3250Hd5GjyjaVS7xGfi/nG+i+vo21h7EKGO" +
            "IXtoYXIPBGDv1WOfKmBf2Z3/k74ievnyDW0k+szaggJ/pk93FIz4j3I2hLqsmnf3J9jPy7s7Eezn5cU28R0NrhvSfYt0bsN1n+oZVw8X7LcGXI+onpPv6VGOP52KP1v9/SDE+1QKr9Xf" +
            "JEK8T7YYL/13jhDvwRReq7+dhHifMMv/Pab/AQ==";
    }
}
